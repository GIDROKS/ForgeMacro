using System.Drawing;

namespace RobloxResourceMacro.Models
{
    /// <summary>
    /// Результат детекции ресурса на экране
    /// </summary>
    public class DetectionResult
    {
        /// <summary>
        /// Был ли найден ресурс
        /// </summary>
        public bool Found { get; set; }

        /// <summary>
        /// Координата X центра ресурса на экране
        /// </summary>
        public int CenterX { get; set; }

        /// <summary>
        /// Координата Y центра ресурса на экране
        /// </summary>
        public int CenterY { get; set; }

        /// <summary>
        /// Прямоугольник, ограничивающий найденный ресурс
        /// </summary>
        public Rectangle BoundingBox { get; set; }

        /// <summary>
        /// Уверенность детекции (0.0 - 1.0)
        /// </summary>
        public double Confidence { get; set; }

        /// <summary>
        /// Расстояние от центра экрана (для определения направления движения)
        /// </summary>
        public int DistanceFromCenter { get; set; }

        /// <summary>
        /// Угол направления к ресурсу от центра экрана (в градусах)
        /// </summary>
        public double AngleFromCenter { get; set; }

        public DetectionResult()
        {
            Found = false;
            CenterX = 0;
            CenterY = 0;
            BoundingBox = Rectangle.Empty;
            Confidence = 0.0;
            DistanceFromCenter = 0;
            AngleFromCenter = 0.0;
        }
    }
}

