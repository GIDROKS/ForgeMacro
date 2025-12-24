using System;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using RobloxResourceMacro.Core;
using RobloxResourceMacro.Detection;
using RobloxResourceMacro.Models;
using RobloxResourceMacro.Services;
using Emgu.CV;
using Emgu.CV.Structure;

namespace RobloxResourceMacro
{
    public partial class MainWindow : Window
    {
        private readonly ScreenCapture _screenCapture;
        private readonly ResourceDetector _resourceDetector;
        private readonly KeyboardController _keyboardController;
        private readonly MovementService _movementService;

        private DispatcherTimer? _mainLoopTimer;
        private int _resourcesDetectedCount = 0;
        private bool _isRunning = false;
        private DetectionResult? _lastDetectionResult;

        public MainWindow()
        {
            try
            {
                InitializeComponent();

                _screenCapture = new ScreenCapture();
                _resourceDetector = new ResourceDetector(0.60);
                _keyboardController = new KeyboardController();
                _movementService = new MovementService(_keyboardController);

                this.Loaded += MainWindow_Loaded;
                this.Closing += MainWindow_Closing;

                LogMessage("Макрос инициализирован");
                LogMessage("Загрузите шаблон ресурса для начала работы");
            }
            catch (Exception ex)
            {
                System.IO.File.WriteAllText("constructor_error.txt", 
                    $"Ошибка в конструкторе MainWindow:\n{ex.Message}\n\n{ex.StackTrace}");
                throw;
            }
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            UpdateTemplateCount();
        }

        private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            StopMacro();
            _resourceDetector?.Dispose();
            _keyboardController.ReleaseAllKeys();
        }

        private void LoadTemplateButton_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog
            {
                Title = "Выберите изображение шаблона ресурса",
                Filter = "Изображения|*.png;*.jpg;*.jpeg;*.bmp|Все файлы|*.*",
                Multiselect = false
            };

            if (openFileDialog.ShowDialog() == true)
            {
                string filePath = openFileDialog.FileName;
                string fileName = System.IO.Path.GetFileNameWithoutExtension(filePath);

                // Пока просто загружаем без OCR
                // TODO: Добавить простой диалог для названия ресурса
                bool success = _resourceDetector.AddTemplateFromFile(filePath, fileName, "");

                if (success)
                {
                    LogMessage($"✅ Шаблон '{fileName}' успешно загружен");
                    UpdateTemplateCount();
                }
                else
                {
                    LogMessage($"❌ Ошибка загрузки шаблона '{fileName}'");
                    MessageBox.Show("Не удалось загрузить шаблон. Проверьте формат файла.",
                        "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void ClearTemplatesButton_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(
                "Вы уверены, что хотите очистить все шаблоны?",
                "Подтверждение",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                _resourceDetector.ClearTemplates();
                LogMessage("🗑️ Все шаблоны очищены");
                UpdateTemplateCount();
            }
        }

        private void StartButton_Click(object sender, RoutedEventArgs e)
        {
            if (_resourceDetector.GetTemplateCount() == 0)
            {
                MessageBox.Show(
                    "Сначала загрузите хотя бы один шаблон ресурса!",
                    "Нет шаблонов",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            StartMacro();
        }

        private void StopButton_Click(object sender, RoutedEventArgs e)
        {
            StopMacro();
        }

        private void ExitButton_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private void ThresholdSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (ThresholdValueText != null)
            {
                ThresholdValueText.Text = e.NewValue.ToString("F2");
                _resourceDetector.MinConfidence = e.NewValue;
            }
        }

        private void ReachedThresholdSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (ReachedThresholdValueText != null)
            {
                ReachedThresholdValueText.Text = ((int)e.NewValue).ToString();
                _movementService.ReachedThreshold = (int)e.NewValue;
            }
        }

        private void StartMacro()
        {
            if (_isRunning) return;

            _isRunning = true;
            _resourcesDetectedCount = 0;

            StartButton.IsEnabled = false;
            StopButton.IsEnabled = true;
            LoadTemplateButton.IsEnabled = false;
            ClearTemplatesButton.IsEnabled = false;
            ThresholdSlider.IsEnabled = false;
            ReachedThresholdSlider.IsEnabled = false;

            StatusText.Text = "Статус: Работает";
            LogMessage("▶️ Макрос запущен");

            _mainLoopTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(100)
            };
            _mainLoopTimer.Tick += MainLoop_Tick;
            _mainLoopTimer.Start();
        }

        private void StopMacro()
        {
            if (!_isRunning) return;

            _isRunning = false;

            if (_mainLoopTimer != null)
            {
                _mainLoopTimer.Stop();
                _mainLoopTimer.Tick -= MainLoop_Tick;
                _mainLoopTimer = null;
            }

            _movementService.Stop();
            _keyboardController.ReleaseAllKeys();

            StartButton.IsEnabled = true;
            StopButton.IsEnabled = false;
            LoadTemplateButton.IsEnabled = true;
            ClearTemplatesButton.IsEnabled = true;
            ThresholdSlider.IsEnabled = true;
            ReachedThresholdSlider.IsEnabled = true;

            StatusText.Text = "Статус: Остановлен";
            LogMessage("⏹️ Макрос остановлен");
        }

        private void MainLoop_Tick(object? sender, EventArgs e)
        {
            try
            {
                var screenImage = _screenCapture.CaptureScreenAsImage();
                if (screenImage == null)
                {
                    LogMessage("⚠️ Ошибка захвата экрана");
                    return;
                }

                if (ShowDebugCheckBox.IsChecked == true)
                {
                    LogMessage($"🔍 Сканирование... Разрешение: {screenImage.Width}x{screenImage.Height}");
                }

                var detectionResult = _resourceDetector.DetectResource(screenImage);

                // Обновляем показ уверенности
                Dispatcher.Invoke(() =>
                {
                    if (detectionResult.Found)
                    {
                        ConfidenceText.Text = $"Текущая уверенность: {detectionResult.Confidence:F2} ✅";
                        ConfidenceText.Foreground = new System.Windows.Media.SolidColorBrush(
                            System.Windows.Media.Color.FromRgb(40, 167, 69));
                    }
                    else
                    {
                        ConfidenceText.Text = "Текущая уверенность: —";
                        ConfidenceText.Foreground = new System.Windows.Media.SolidColorBrush(
                            System.Windows.Media.Color.FromRgb(170, 170, 170));
                    }
                });

                if (detectionResult.Found)
                {
                    if (_lastDetectionResult == null || !_lastDetectionResult.Found)
                    {
                        _resourcesDetectedCount++;
                        LogMessage($"🎯 Ресурс обнаружен! Уверенность: {detectionResult.Confidence:F2}");
                        LogMessage($"   Позиция: ({detectionResult.CenterX}, {detectionResult.CenterY})");
                        LogMessage($"   Расстояние от центра: {detectionResult.DistanceFromCenter}px");
                    }

                    bool reached = _movementService.MoveTowardsResource(
                        detectionResult,
                        screenImage.Width,
                        screenImage.Height);

                    if (reached)
                    {
                        LogMessage("✅ Ресурс достигнут!");
                    }
                }
                else
                {
                    if (_lastDetectionResult != null && _lastDetectionResult.Found)
                    {
                        LogMessage("❌ Ресурс потерян");
                    }

                    if (ShowDebugCheckBox.IsChecked == true)
                    {
                        LogMessage("🔎 Ресурс не найден, продолжаю поиск...");
                    }

                    _movementService.Stop();
                }

                _lastDetectionResult = detectionResult;
                UpdateResourceCount();
                screenImage.Dispose();
            }
            catch (Exception ex)
            {
                LogMessage($"❌ Ошибка: {ex.Message}");
            }
        }

        private void LogMessage(string message)
        {
            string timestamp = DateTime.Now.ToString("HH:mm:ss");
            string logEntry = $"[{timestamp}] {message}\n";

            Dispatcher.Invoke(() =>
            {
                LogTextBox.AppendText(logEntry);
                
                var lines = LogTextBox.Text.Split('\n');
                if (lines.Length > 500)
                {
                    LogTextBox.Text = string.Join("\n", lines.Skip(lines.Length - 500));
                }
                
                if (LogScrollViewer != null)
                {
                    LogScrollViewer.ScrollToEnd();
                }
            });
        }

        private void ClearLogButton_Click(object sender, RoutedEventArgs e)
        {
            LogTextBox.Clear();
            LogMessage("🗑️ Лог очищен");
        }

        private void UpdateTemplateCount()
        {
            int count = _resourceDetector.GetTemplateCount();
            TemplateCountText.Text = $"Загружено шаблонов: {count}";
        }

        private void UpdateResourceCount()
        {
            ResourceCountText.Text = $"Обнаружено ресурсов: {_resourcesDetectedCount}";
        }

        private void UseMultiScaleCheckBox_Checked(object sender, RoutedEventArgs e)
        {
            if (_resourceDetector != null)
            {
                _resourceDetector.UseMultiScale = true;
                LogMessage("✅ Multi-Scale поиск включен");
            }
        }

        private void UseMultiScaleCheckBox_Unchecked(object sender, RoutedEventArgs e)
        {
            if (_resourceDetector != null)
            {
                _resourceDetector.UseMultiScale = false;
                LogMessage("❌ Multi-Scale поиск отключен");
            }
        }

        private void UseOCRCheckBox_Checked(object sender, RoutedEventArgs e)
        {
            if (_resourceDetector == null) return;

            if (!_resourceDetector.InitializeOCR())
            {
                UseOCRCheckBox.IsChecked = false;
                MessageBox.Show(
                    "Не удалось инициализировать OCR.\nПроверьте наличие файла tessdata\\eng.traineddata",
                    "Ошибка OCR",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return;
            }
            
            _resourceDetector.UseOCRValidation = true;
            LogMessage("✅ OCR проверка включена");
        }

        private void UseOCRCheckBox_Unchecked(object sender, RoutedEventArgs e)
        {
            if (_resourceDetector != null)
            {
                _resourceDetector.UseOCRValidation = false;
                LogMessage("❌ OCR проверка отключена");
            }
        }

        private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (LogScrollViewer != null)
            {
                LogScrollViewer.ScrollToEnd();
            }
        }
    }
}
