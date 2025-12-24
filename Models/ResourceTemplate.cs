using System;
using System.IO;
using Emgu.CV;
using Emgu.CV.Structure;

namespace RobloxResourceMacro.Models
{
    /// <summary>
    /// Шаблон ресурса для детекции
    /// </summary>
    public class ResourceTemplate
    {
        /// <summary>
        /// Имя шаблона (название камня для OCR проверки)
        /// Например: "Iron Ore", "Gold Ore", "Diamond"
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// Путь к файлу шаблона
        /// </summary>
        public string FilePath { get; set; }

        /// <summary>
        /// Изображение шаблона (OpenCV)
        /// </summary>
        public Image<Bgr, byte>? TemplateImage { get; set; }

        /// <summary>
        /// Ширина шаблона
        /// </summary>
        public int Width => TemplateImage?.Width ?? 0;

        /// <summary>
        /// Высота шаблона
        /// </summary>
        public int Height => TemplateImage?.Height ?? 0;

        /// <summary>
        /// Минимальный порог совпадения (0.0 - 1.0)
        /// </summary>
        public double MatchThreshold { get; set; }

        /// <summary>
        /// Название ресурса для OCR проверки
        /// Используется для отличия камней от врагов
        /// </summary>
        public string ResourceName { get; set; }

        /// <summary>
        /// Включить OCR проверку для этого шаблона
        /// </summary>
        public bool UseOCRValidation { get; set; }

        public ResourceTemplate(string name, string filePath, string resourceName = "", double matchThreshold = 0.7)
        {
            Name = name;
            FilePath = filePath;
            ResourceName = resourceName;
            MatchThreshold = matchThreshold;
            UseOCRValidation = !string.IsNullOrEmpty(resourceName);
        }

        /// <summary>
        /// Загрузить изображение шаблона
        /// </summary>
        public bool LoadImage()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    TemplateImage = new Image<Bgr, byte>(FilePath);
                    return true;
                }
                return false;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Освободить ресурсы
        /// </summary>
        public void Dispose()
        {
            TemplateImage?.Dispose();
        }
    }
}

