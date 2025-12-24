using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace RobloxResourceMacro.Utils
{
    /// <summary>
    /// Класс для сохранения и загрузки конфигурации шаблонов
    /// </summary>
    public class TemplateStorage
    {
        public class TemplateConfig
        {
            public string Name { get; set; } = "";
            public string FilePath { get; set; } = "";
            public string ResourceName { get; set; } = "";
            public double MatchThreshold { get; set; } = 0.7;
        }

        private static string GetConfigPath()
        {
            string appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string configDir = Path.Combine(appDataPath, "RobloxResourceMacro");
            
            if (!Directory.Exists(configDir))
            {
                Directory.CreateDirectory(configDir);
            }

            return Path.Combine(configDir, "templates.json");
        }

        /// <summary>
        /// Сохранить конфигурацию шаблонов
        /// </summary>
        public static void SaveTemplates(List<TemplateConfig> templates)
        {
            try
            {
                string json = JsonSerializer.Serialize(templates, new JsonSerializerOptions 
                { 
                    WriteIndented = true 
                });
                
                File.WriteAllText(GetConfigPath(), json);
                Console.WriteLine($"✅ Конфигурация шаблонов сохранена: {GetConfigPath()}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️ Ошибка сохранения конфигурации: {ex.Message}");
            }
        }

        /// <summary>
        /// Загрузить конфигурацию шаблонов
        /// </summary>
        public static List<TemplateConfig> LoadTemplates()
        {
            try
            {
                string configPath = GetConfigPath();
                
                if (!File.Exists(configPath))
                {
                    return new List<TemplateConfig>();
                }

                string json = File.ReadAllText(configPath);
                var templates = JsonSerializer.Deserialize<List<TemplateConfig>>(json);
                
                Console.WriteLine($"✅ Конфигурация шаблонов загружена: {templates?.Count ?? 0} шаблонов");
                
                return templates ?? new List<TemplateConfig>();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"⚠️ Ошибка загрузки конфигурации: {ex.Message}");
                return new List<TemplateConfig>();
            }
        }
    }
}

