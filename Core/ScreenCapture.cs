using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Emgu.CV;
using Emgu.CV.CvEnum;
using Emgu.CV.Structure;
using Emgu.CV.Util;

namespace RobloxResourceMacro.Core
{
    /// <summary>
    /// Класс для захвата экрана
    /// Использует Windows API для максимальной производительности
    /// </summary>
    public class ScreenCapture
    {
        #region Windows API
        
        [DllImport("user32.dll")]
        private static extern IntPtr GetDesktopWindow();

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindowDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern bool BitBlt(IntPtr hdcDest, int xDest, int yDest, int wDest, int hDest,
            IntPtr hdcSource, int xSrc, int ySrc, CopyPixelOperation rop);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int nWidth, int nHeight);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr hObject);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        #endregion

        /// <summary>
        /// Захватить весь экран как Bitmap
        /// </summary>
        public Bitmap? CaptureScreen()
        {
            try
            {
                // Получаем размеры экрана
                int screenWidth = Screen.PrimaryScreen?.Bounds.Width ?? 1920;
                int screenHeight = Screen.PrimaryScreen?.Bounds.Height ?? 1080;

                // Создаем Bitmap для хранения скриншота
                Bitmap bitmap = new Bitmap(screenWidth, screenHeight, PixelFormat.Format24bppRgb);

                using (Graphics graphics = Graphics.FromImage(bitmap))
                {
                    // Копируем содержимое экрана в Bitmap
                    graphics.CopyFromScreen(0, 0, 0, 0, new Size(screenWidth, screenHeight));
                }

                return bitmap;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка захвата экрана: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Захватить определенную область экрана
        /// </summary>
        public Bitmap? CaptureRegion(Rectangle region)
        {
            try
            {
                Bitmap bitmap = new Bitmap(region.Width, region.Height, PixelFormat.Format24bppRgb);

                using (Graphics graphics = Graphics.FromImage(bitmap))
                {
                    graphics.CopyFromScreen(region.X, region.Y, 0, 0, region.Size);
                }

                return bitmap;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка захвата региона: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Захватить экран как Image для OpenCV
        /// Это основной метод для работы с детекцией
        /// </summary>
        public Image<Bgr, byte>? CaptureScreenAsImage()
        {
            try
            {
                Bitmap? bitmap = CaptureScreen();
                if (bitmap == null) return null;

                // Конвертируем Bitmap в формат OpenCV используя Mat
                Mat mat = new Mat();
                CvInvoke.Imdecode(BitmapToBytes(bitmap), ImreadModes.Color, mat);
                
                // Если Imdecode не сработал, используем прямую конвертацию
                if (mat.IsEmpty)
                {
                    mat = BitmapToMat(bitmap);
                }
                
                Image<Bgr, byte> image = mat.ToImage<Bgr, byte>();
                mat.Dispose();
                bitmap.Dispose();

                return image;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка конвертации в OpenCV Image: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Захватить область экрана как Image для OpenCV
        /// </summary>
        public Image<Bgr, byte>? CaptureRegionAsImage(Rectangle region)
        {
            try
            {
                Bitmap? bitmap = CaptureRegion(region);
                if (bitmap == null) return null;

                // Конвертируем Bitmap в Mat
                Mat mat = BitmapToMat(bitmap);
                Image<Bgr, byte> image = mat.ToImage<Bgr, byte>();
                mat.Dispose();
                bitmap.Dispose();

                return image;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка конвертации региона в OpenCV Image: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Конвертировать Bitmap в Mat
        /// </summary>
        private Mat BitmapToMat(Bitmap bitmap)
        {
            // Создаем Mat нужного размера
            Mat mat = new Mat(bitmap.Height, bitmap.Width, DepthType.Cv8U, 3);
            
            // Блокируем биты bitmap для прямого доступа
            BitmapData bmpData = bitmap.LockBits(
                new Rectangle(0, 0, bitmap.Width, bitmap.Height),
                ImageLockMode.ReadOnly,
                PixelFormat.Format24bppRgb);

            // Копируем данные
            CvInvoke.cvCopy(bmpData.Scan0, mat.DataPointer, IntPtr.Zero);
            
            bitmap.UnlockBits(bmpData);

            // Конвертируем BGR в RGB (OpenCV использует BGR)
            Mat result = new Mat();
            CvInvoke.CvtColor(mat, result, ColorConversion.Rgb2Bgr);
            mat.Dispose();

            return result;
        }

        /// <summary>
        /// Конвертировать Bitmap в байтовый массив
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
        /// Получить центральную область экрана (для оптимизации)
        /// Обычно объекты находятся в центре поля зрения игрока
        /// </summary>
        public Rectangle GetCenterRegion(double scaleFactor = 0.6)
        {
            int screenWidth = Screen.PrimaryScreen?.Bounds.Width ?? 1920;
            int screenHeight = Screen.PrimaryScreen?.Bounds.Height ?? 1080;

            int width = (int)(screenWidth * scaleFactor);
            int height = (int)(screenHeight * scaleFactor);
            int x = (screenWidth - width) / 2;
            int y = (screenHeight - height) / 2;

            return new Rectangle(x, y, width, height);
        }
    }
}

