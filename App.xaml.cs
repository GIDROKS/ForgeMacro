using System;
using System.Windows;

namespace RobloxResourceMacro
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // Обработка необработанных исключений
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
            DispatcherUnhandledException += App_DispatcherUnhandledException;
        }

        private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            var exception = e.ExceptionObject as Exception;
            MessageBox.Show(
                $"Критическая ошибка: {exception?.Message}\n\n{exception?.StackTrace}",
                "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }

        private void App_DispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
        {
            // Логируем ошибку в файл
            try
            {
                System.IO.File.WriteAllText("error_log.txt", 
                    $"Ошибка: {e.Exception.Message}\n\n" +
                    $"StackTrace:\n{e.Exception.StackTrace}\n\n" +
                    $"InnerException: {e.Exception.InnerException?.Message}");
            }
            catch { }

            MessageBox.Show(
                $"Ошибка: {e.Exception.Message}\n\n" +
                $"Детали сохранены в error_log.txt",
                "Ошибка",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            
            e.Handled = true;
        }
    }
}

