using System;
using System.Drawing;
using System.IO;
using Emgu.CV;
using Emgu.CV.CvEnum;
using Emgu.CV.Structure;
using Tesseract;
using RobloxResourceMacro.Models;

namespace RobloxResourceMacro.Detection
{
    /// <summary>
    /// Валидатор для проверки текста над объектом через OCR
    /// Используется для отличия камней от врагов
    /// </summary>
    public class OCRValidator : IDisposable
    {
        private TesseractEngine? _engine;
        private readonly object _lockObject = new object();
        private bool _isInitialized = false;

        /// <summary>
        /// Высота области для проверки GUI над объектом (в пикселях)
        /// </summary>
        public int GuiCheckHeight { get; set; } = 80;

        /// <summary>
        /// Инициализировать OCR движок
        /// </summary>
        public bool Initialize()
        {
            lock (_lockObject)
            {
                if (_isInitialized) return true;

                try
                {
                    // Путь к tessdata
                    string tessdataPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tessdata");
                    
                    // Если папка не существует - создаем и скачиваем данные
                    if (!Directory.Exists(tessdataPath))
                    {
                        Directory.CreateDirectory(tessdataPath);
                        Console.WriteLine("⚠️ Папка tessdata не найдена. OCR может не работать.");
                        Console.WriteLine("📥 Скачайте eng.traineddata из: https://github.com/tesseract-ocr/tessdata");
                        return false;
                    }

                    // Инициализация Tesseract
                    _engine = new TesseractEngine(tessdataPath, "eng", EngineMode.Default);
                    
                    // Настройки для лучшего распознавания GUI текста
                    _engine.SetVariable("tessedit_char_whitelist", "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 ");
                    
                    _isInitialized = true;
                    Console.WriteLine("✅ OCR инициализирован успешно");
                    return true;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"❌ Ошибка инициализации OCR: {ex.Message}");
                    return false;
                }
            }
        }

        /// <summary>
        /// Проверить, является ли объект камнем (по названию ресурса)
        /// </summary>
        public bool ValidateResource(Image<Bgr, byte> screenImage, DetectionResult detection, string expectedResourceName)
        {
            if (!_isInitialized || _engine == null)
            {
                Console.WriteLine("⚠️ OCR не инициализирован, пропускаем проверку");
                return true; // Если OCR не работает - пропускаем проверку
            }

            if (string.IsNullOrWhiteSpace(expectedResourceName))
            {
                // Нет названия для проверки - считаем валидным
                return true;
            }

            try
            {
                // Получаем область над объектом
                var guiArea = GetAreaAboveObject(screenImage, detection);
                if (guiArea == null) return true;

                // Распознаем текст
                string recognizedText = RecognizeText(guiArea);
                
                // Проверяем совпадение
                bool isValid = IsResourceNameMatch(recognizedText, expectedResourceName);

                if (isValid)
                {
                    Console.WriteLine($"✅ OCR: '{recognizedText}' совпадает с '{expectedResourceName}'");
                }
                else
                {
                    Console.WriteLine($"❌ OCR: '{recognizedText}' НЕ совпадает с '{expectedResourceName}' (возможно враг)");
                }

                guiArea.Dispose();
                return isValid;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️ Ошибка OCR валидации: {ex.Message}");
                return true; // При ошибке - пропускаем
            }
        }

        /// <summary>
        /// Получить область над объектом (где должен быть GUI текст)
        /// </summary>
        private Image<Bgr, byte>? GetAreaAboveObject(Image<Bgr, byte> screenImage, DetectionResult detection)
        {
            try
            {
                // Координаты области над объектом
                int x = Math.Max(0, detection.BoundingBox.X);
                int y = Math.Max(0, detection.BoundingBox.Y - GuiCheckHeight);
                int width = Math.Min(detection.BoundingBox.Width, screenImage.Width - x);
                int height = Math.Min(GuiCheckHeight, screenImage.Height - y);

                if (width <= 0 || height <= 0) return null;

                // Вырезаем область
                var roi = new Rectangle(x, y, width, height);
                var areaImage = screenImage.GetSubRect(roi);

                return areaImage;
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Распознать текст на изображении
        /// </summary>
        private string RecognizeText(Image<Bgr, byte> image)
        {
            lock (_lockObject)
            {
                if (_engine == null) return "";

                try
                {
                    // Конвертируем Image в Bitmap
                    Bitmap bitmap = ConvertToBitmap(image);
                    
                    // Улучшаем изображение для лучшего распознавания
                    using (Bitmap preprocessed = PreprocessImage(bitmap))
                    {
                        // Конвертируем Bitmap в Pix для Tesseract
                        using (var pix = Pix.LoadFromMemory(BitmapToBytes(preprocessed)))
                        {
                            // Распознаем текст через Tesseract
                            using (var page = _engine.Process(pix, PageSegMode.Auto))
                            {
                                string text = page.GetText().Trim();
                                bitmap.Dispose();
                                return text;
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Ошибка распознавания текста: {ex.Message}");
                    return "";
                }
            }
        }

        /// <summary>
        /// Конвертировать Bitmap в массив байтов
        /// </summary>
        private byte[] BitmapToBytes(Bitmap bitmap)
        {
            using (var stream = new System.IO.MemoryStream())
            {
                bitmap.Save(stream, System.Drawing.Imaging.ImageFormat.Png);
                return stream.ToArray();
            }
        }

        /// <summary>
        /// Конвертировать EmguCV Image в Bitmap
        /// </summary>
        private Bitmap ConvertToBitmap(Image<Bgr, byte> image)
        {
            // Создаем Bitmap нужного размера
            Bitmap bitmap = new Bitmap(image.Width, image.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
            
            // Копируем данные из Mat в Bitmap
            var data = bitmap.LockBits(
                new Rectangle(0, 0, bitmap.Width, bitmap.Height),
                System.Drawing.Imaging.ImageLockMode.WriteOnly,
                System.Drawing.Imaging.PixelFormat.Format24bppRgb);

            // Конвертируем BGR в RGB
            var mat = image.Mat;
            var rgbMat = new Mat();
            CvInvoke.CvtColor(mat, rgbMat, ColorConversion.Bgr2Rgb);
            
            // Копируем данные
            System.Runtime.InteropServices.Marshal.Copy(
                rgbMat.DataPointer, 
                new byte[data.Stride * data.Height], 
                0, 
                data.Stride * data.Height);
            
            bitmap.UnlockBits(data);
            rgbMat.Dispose();
            
            return bitmap;
        }

        /// <summary>
        /// Предобработка изображения для лучшего OCR
        /// </summary>
        private Bitmap PreprocessImage(Bitmap original)
        {
            // Увеличиваем размер в 2 раза
            int newWidth = original.Width * 2;
            int newHeight = original.Height * 2;
            Bitmap resized = new Bitmap(original, newWidth, newHeight);
            
            // Конвертируем в grayscale
            Bitmap grayscale = new Bitmap(resized.Width, resized.Height);
            using (Graphics g = Graphics.FromImage(grayscale))
            {
                var matrix = new System.Drawing.Imaging.ColorMatrix(new float[][]
                {
                    new float[] {0.299f, 0.299f, 0.299f, 0, 0},
                    new float[] {0.587f, 0.587f, 0.587f, 0, 0},
                    new float[] {0.114f, 0.114f, 0.114f, 0, 0},
                    new float[] {0, 0, 0, 1, 0},
                    new float[] {0, 0, 0, 0, 1}
                });
                
                var attributes = new System.Drawing.Imaging.ImageAttributes();
                attributes.SetColorMatrix(matrix);
                
                g.DrawImage(resized, 
                    new Rectangle(0, 0, resized.Width, resized.Height),
                    0, 0, resized.Width, resized.Height,
                    GraphicsUnit.Pixel, attributes);
            }
            
            resized.Dispose();
            return grayscale;
        }

        /// <summary>
        /// Проверить совпадение распознанного текста с ожидаемым названием ресурса
        /// </summary>
        private bool IsResourceNameMatch(string recognizedText, string expectedName)
        {
            if (string.IsNullOrWhiteSpace(recognizedText)) return false;
            if (string.IsNullOrWhiteSpace(expectedName)) return true;

            // Нормализуем текст (убираем лишние пробелы, приводим к нижнему регистру)
            string recognized = recognizedText.ToLowerInvariant().Trim();
            string expected = expectedName.ToLowerInvariant().Trim();

            // Проверяем точное совпадение
            if (recognized == expected) return true;

            // Проверяем частичное совпадение (содержит название)
            if (recognized.Contains(expected)) return true;

            // Проверяем по словам (например, "Iron Ore" совпадет с "Iron")
            string[] expectedWords = expected.Split(new[] { ' ', '-', '_' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string word in expectedWords)
            {
                if (word.Length >= 3 && recognized.Contains(word))
                {
                    return true; // Совпало хотя бы одно значимое слово
                }
            }

            return false;
        }

        /// <summary>
        /// Освободить ресурсы
        /// </summary>
        public void Dispose()
        {
            lock (_lockObject)
            {
                _engine?.Dispose();
                _engine = null;
                _isInitialized = false;
            }
        }
    }
}

