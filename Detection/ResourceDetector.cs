using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using Emgu.CV;
using Emgu.CV.CvEnum;
using Emgu.CV.Structure;
using Emgu.CV.Util;
using RobloxResourceMacro.Models;

namespace RobloxResourceMacro.Detection
{
    /// <summary>
    /// Класс для детекции ресурсов на экране
    /// Использует Template Matching для поиска объектов
    /// </summary>
    public class ResourceDetector : IDisposable
    {
        private readonly List<ResourceTemplate> _templates;
        private readonly object _lockObject = new object();
        private OCRValidator? _ocrValidator;

        /// <summary>
        /// Минимальный порог уверенности для детекции (0.0 - 1.0)
        /// </summary>
        public double MinConfidence { get; set; }

        /// <summary>
        /// Использовать Multi-Scale поиск
        /// </summary>
        public bool UseMultiScale { get; set; }

        /// <summary>
        /// Использовать OCR для валидации
        /// </summary>
        public bool UseOCRValidation { get; set; }

        /// <summary>
        /// Диапазон масштабов для Multi-Scale
        /// </summary>
        public double[] ScaleRange { get; set; } = new double[] { 0.5, 0.75, 1.0, 1.25, 1.5 };

        public ResourceDetector(double minConfidence = 0.7)
        {
            _templates = new List<ResourceTemplate>();
            MinConfidence = minConfidence;
            UseMultiScale = true;
            UseOCRValidation = false;
        }

        /// <summary>
        /// Добавить шаблон для детекции
        /// </summary>
        public bool AddTemplate(ResourceTemplate template)
        {
            lock (_lockObject)
            {
                if (template.LoadImage())
                {
                    _templates.Add(template);
                    return true;
                }
                return false;
            }
        }

        /// <summary>
        /// Добавить шаблон из файла
        /// </summary>
        public bool AddTemplateFromFile(string filePath, string name = "", string resourceName = "")
        {
            if (string.IsNullOrEmpty(name))
            {
                name = Path.GetFileNameWithoutExtension(filePath);
            }

            var template = new ResourceTemplate(name, filePath, resourceName, MinConfidence);
            return AddTemplate(template);
        }

        /// <summary>
        /// Инициализировать OCR
        /// </summary>
        public bool InitializeOCR()
        {
            if (_ocrValidator == null)
            {
                _ocrValidator = new OCRValidator();
            }
            return _ocrValidator.Initialize();
        }

        /// <summary>
        /// Очистить все шаблоны
        /// </summary>
        public void ClearTemplates()
        {
            lock (_lockObject)
            {
                foreach (var template in _templates)
                {
                    template.Dispose();
                }
                _templates.Clear();
            }
        }

        /// <summary>
        /// Найти ресурс на изображении экрана
        /// </summary>
        public DetectionResult DetectResource(Image<Bgr, byte> screenImage)
        {
            lock (_lockObject)
            {
                if (_templates.Count == 0)
                {
                    return new DetectionResult { Found = false };
                }

                DetectionResult bestResult = new DetectionResult { Found = false };
                double bestConfidence = 0.0;
                ResourceTemplate? bestTemplate = null;

                foreach (var template in _templates)
                {
                    if (template.TemplateImage == null) continue;

                    try
                    {
                        var result = MatchTemplate(screenImage, template.TemplateImage);

                        if (result.Found && result.Confidence > bestConfidence)
                        {
                            bestConfidence = result.Confidence;
                            bestResult = result;
                            bestTemplate = template;
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Ошибка детекции для шаблона {template.Name}: {ex.Message}");
                    }
                }

                if (bestResult.Found)
                {
                    CalculatePositionInfo(bestResult, screenImage.Width, screenImage.Height);

                    // OCR валидация если включена
                    if (UseOCRValidation && _ocrValidator != null && bestTemplate != null && bestTemplate.UseOCRValidation)
                    {
                        bool isValid = _ocrValidator.ValidateResource(screenImage, bestResult, bestTemplate.ResourceName);
                        if (!isValid)
                        {
                            bestResult.Found = false;
                        }
                    }
                }

                return bestResult;
            }
        }

        /// <summary>
        /// Выполнить Template Matching
        /// </summary>
        private DetectionResult MatchTemplate(Image<Bgr, byte> source, Image<Bgr, byte> template)
        {
            if (UseMultiScale)
            {
                return MatchTemplateMultiScale(source, template);
            }
            else
            {
                return MatchTemplateSingleScale(source, template);
            }
        }

        /// <summary>
        /// Multi-Scale Template Matching
        /// </summary>
        private DetectionResult MatchTemplateMultiScale(Image<Bgr, byte> source, Image<Bgr, byte> template)
        {
            DetectionResult bestResult = new DetectionResult();

            foreach (double scale in ScaleRange)
            {
                int newWidth = (int)(template.Width * scale);
                int newHeight = (int)(template.Height * scale);
                
                if (newWidth > source.Width || newHeight > source.Height || newWidth < 10 || newHeight < 10)
                {
                    continue;
                }

                try
                {
                    using (var scaledTemplate = template.Resize(newWidth, newHeight, Emgu.CV.CvEnum.Inter.Cubic))
                    {
                        var result = MatchTemplateSingleScale(source, scaledTemplate);
                        
                        if (result.Found && result.Confidence > bestResult.Confidence)
                        {
                            bestResult = result;
                        }
                    }
                }
                catch
                {
                    // Игнорируем ошибки масштабирования
                }
            }

            return bestResult;
        }

        /// <summary>
        /// Single-Scale Template Matching
        /// </summary>
        private DetectionResult MatchTemplateSingleScale(Image<Bgr, byte> source, Image<Bgr, byte> template)
        {
            DetectionResult result = new DetectionResult();

            // Проверяем, что шаблон не больше исходного изображения
            if (template.Width > source.Width || template.Height > source.Height)
            {
                return result;
            }

            // Создаем матрицу для результатов сравнения
            int resultWidth = source.Width - template.Width + 1;
            int resultHeight = source.Height - template.Height + 1;
            
            using (Mat resultMat = new Mat(resultHeight, resultWidth, DepthType.Cv32F, 1))
            {
                // Выполняем сопоставление (используем нормализованную корреляцию)
                CvInvoke.MatchTemplate(source, template, resultMat, TemplateMatchingType.CcoeffNormed);

                // Находим максимальное значение (лучшее совпадение)
                double minVal = 0, maxVal = 0;
                Point minLoc = new Point();
                Point maxLoc = new Point();
                CvInvoke.MinMaxLoc(resultMat, ref minVal, ref maxVal, ref minLoc, ref maxLoc);

                // Проверяем, превышает ли совпадение порог
                if (maxVal >= MinConfidence)
                {
                    result.Found = true;
                    result.Confidence = maxVal;
                    
                    // Вычисляем bounding box
                    result.BoundingBox = new Rectangle(maxLoc.X, maxLoc.Y, template.Width, template.Height);
                    
                    // Вычисляем центр найденного объекта
                    result.CenterX = maxLoc.X + template.Width / 2;
                    result.CenterY = maxLoc.Y + template.Height / 2;
                }
            }

            return result;
        }

        /// <summary>
        /// Вычислить информацию о позиции относительно центра экрана
        /// </summary>
        private void CalculatePositionInfo(DetectionResult result, int screenWidth, int screenHeight)
        {
            // Центр экрана
            int centerX = screenWidth / 2;
            int centerY = screenHeight / 2;

            // Вектор от центра экрана к объекту
            int deltaX = result.CenterX - centerX;
            int deltaY = result.CenterY - centerY;

            // Расстояние от центра
            result.DistanceFromCenter = (int)Math.Sqrt(deltaX * deltaX + deltaY * deltaY);

            // Угол направления (в градусах, 0° = вправо, 90° = вверх)
            result.AngleFromCenter = Math.Atan2(-deltaY, deltaX) * (180.0 / Math.PI);
            if (result.AngleFromCenter < 0)
            {
                result.AngleFromCenter += 360;
            }
        }

        /// <summary>
        /// Нарисовать прямоугольник вокруг найденного ресурса (для отладки)
        /// </summary>
        public Image<Bgr, byte> DrawDetectionResult(Image<Bgr, byte> image, DetectionResult result)
        {
            if (!result.Found) return image.Clone();

            var resultImage = image.Clone();

            // Рисуем прямоугольник вокруг объекта
            CvInvoke.Rectangle(resultImage, result.BoundingBox, new MCvScalar(0, 255, 0), 2);

            // Рисуем крестик в центре
            int crossSize = 10;
            CvInvoke.Line(resultImage,
                new Point(result.CenterX - crossSize, result.CenterY),
                new Point(result.CenterX + crossSize, result.CenterY),
                new MCvScalar(0, 0, 255), 2);
            CvInvoke.Line(resultImage,
                new Point(result.CenterX, result.CenterY - crossSize),
                new Point(result.CenterX, result.CenterY + crossSize),
                new MCvScalar(0, 0, 255), 2);

            // Рисуем линию от центра экрана к объекту
            CvInvoke.Line(resultImage,
                new Point(image.Width / 2, image.Height / 2),
                new Point(result.CenterX, result.CenterY),
                new MCvScalar(255, 0, 0), 1);

            // Добавляем текст с уверенностью
            string confidenceText = $"{result.Confidence:F2}";
            CvInvoke.PutText(resultImage, confidenceText,
                new Point(result.BoundingBox.X, result.BoundingBox.Y - 5),
                FontFace.HersheySimplex, 0.5, new MCvScalar(0, 255, 0), 1);

            return resultImage;
        }

        /// <summary>
        /// Получить количество загруженных шаблонов
        /// </summary>
        public int GetTemplateCount()
        {
            lock (_lockObject)
            {
                return _templates.Count;
            }
        }

        /// <summary>
        /// Освободить ресурсы
        /// </summary>
        public void Dispose()
        {
            ClearTemplates();
            _ocrValidator?.Dispose();
        }
    }
}

