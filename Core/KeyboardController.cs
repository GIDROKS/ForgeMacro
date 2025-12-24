using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;

namespace RobloxResourceMacro.Core
{
    /// <summary>
    /// Контроллер для симуляции нажатий клавиатуры
    /// Использует Windows API для отправки виртуальных клавиш
    /// </summary>
    public class KeyboardController
    {
        #region Windows API

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        private const uint KEYEVENTF_KEYDOWN = 0x0000;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        // Virtual Key Codes
        public enum VK : byte
        {
            W = 0x57,
            A = 0x41,
            S = 0x53,
            D = 0x44,
            SPACE = 0x20,
            CONTROL = 0x11,
            SHIFT = 0x10
        }

        #endregion

        private readonly HashSet<VK> _pressedKeys;
        private readonly object _lockObject = new object();

        public KeyboardController()
        {
            _pressedKeys = new HashSet<VK>();
        }

        #region Базовые методы нажатия клавиш

        /// <summary>
        /// Нажать клавишу (нажать и отпустить)
        /// </summary>
        public void PressKey(VK key)
        {
            try
            {
                keybd_event((byte)key, 0, KEYEVENTF_KEYDOWN, UIntPtr.Zero);
                System.Threading.Thread.Sleep(50);
                keybd_event((byte)key, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка нажатия клавиши {key}: {ex.Message}");
            }
        }

        /// <summary>
        /// Зажать клавишу (без отпускания)
        /// </summary>
        public void KeyDown(VK key)
        {
            lock (_lockObject)
            {
                try
                {
                    if (!_pressedKeys.Contains(key))
                    {
                        keybd_event((byte)key, 0, KEYEVENTF_KEYDOWN, UIntPtr.Zero);
                        _pressedKeys.Add(key);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Ошибка зажатия клавиши {key}: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Отпустить клавишу
        /// </summary>
        public void KeyUp(VK key)
        {
            lock (_lockObject)
            {
                try
                {
                    if (_pressedKeys.Contains(key))
                    {
                        keybd_event((byte)key, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
                        _pressedKeys.Remove(key);
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Ошибка отпускания клавиши {key}: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Отпустить все зажатые клавиши
        /// </summary>
        public void ReleaseAllKeys()
        {
            lock (_lockObject)
            {
                var keys = _pressedKeys.ToList();
                foreach (var key in keys)
                {
                    KeyUp(key);
                }
            }
        }

        #endregion

        #region Методы для движения (WASD)

        /// <summary>
        /// Двигаться вперед (W)
        /// </summary>
        public void MoveForward(bool hold = false)
        {
            if (hold)
                KeyDown(VK.W);
            else
                PressKey(VK.W);
        }

        /// <summary>
        /// Двигаться назад (S)
        /// </summary>
        public void MoveBackward(bool hold = false)
        {
            if (hold)
                KeyDown(VK.S);
            else
                PressKey(VK.S);
        }

        /// <summary>
        /// Двигаться влево (A)
        /// </summary>
        public void MoveLeft(bool hold = false)
        {
            if (hold)
                KeyDown(VK.A);
            else
                PressKey(VK.A);
        }

        /// <summary>
        /// Двигаться вправо (D)
        /// </summary>
        public void MoveRight(bool hold = false)
        {
            if (hold)
                KeyDown(VK.D);
            else
                PressKey(VK.D);
        }

        /// <summary>
        /// Прыжок (Space)
        /// </summary>
        public void Jump()
        {
            PressKey(VK.SPACE);
        }

        /// <summary>
        /// Остановить все движение (отпустить WASD)
        /// </summary>
        public void StopMovement()
        {
            KeyUp(VK.W);
            KeyUp(VK.A);
            KeyUp(VK.S);
            KeyUp(VK.D);
        }

        #endregion

        #region Комбинированное движение

        /// <summary>
        /// Двигаться в направлении по углу (0° = вправо, 90° = вперед, 180° = влево, 270° = назад)
        /// </summary>
        public void MoveInDirection(double angleInDegrees, bool hold = false)
        {
            // Нормализуем угол в диапазон 0-360
            while (angleInDegrees < 0) angleInDegrees += 360;
            while (angleInDegrees >= 360) angleInDegrees -= 360;

            // Останавливаем текущее движение
            if (hold) StopMovement();

            // Определяем направление на основе угла
            // 45° зоны для каждого направления и диагоналей
            
            if (angleInDegrees >= 337.5 || angleInDegrees < 22.5)
            {
                // Вправо (D)
                MoveRight(hold);
            }
            else if (angleInDegrees >= 22.5 && angleInDegrees < 67.5)
            {
                // Вперед-вправо (W+D)
                MoveForward(hold);
                MoveRight(hold);
            }
            else if (angleInDegrees >= 67.5 && angleInDegrees < 112.5)
            {
                // Вперед (W)
                MoveForward(hold);
            }
            else if (angleInDegrees >= 112.5 && angleInDegrees < 157.5)
            {
                // Вперед-влево (W+A)
                MoveForward(hold);
                MoveLeft(hold);
            }
            else if (angleInDegrees >= 157.5 && angleInDegrees < 202.5)
            {
                // Влево (A)
                MoveLeft(hold);
            }
            else if (angleInDegrees >= 202.5 && angleInDegrees < 247.5)
            {
                // Назад-влево (S+A)
                MoveBackward(hold);
                MoveLeft(hold);
            }
            else if (angleInDegrees >= 247.5 && angleInDegrees < 292.5)
            {
                // Назад (S)
                MoveBackward(hold);
            }
            else if (angleInDegrees >= 292.5 && angleInDegrees < 337.5)
            {
                // Назад-вправо (S+D)
                MoveBackward(hold);
                MoveRight(hold);
            }
        }

        #endregion

        /// <summary>
        /// Проверить, зажата ли клавиша
        /// </summary>
        public bool IsKeyPressed(VK key)
        {
            lock (_lockObject)
            {
                return _pressedKeys.Contains(key);
            }
        }

        /// <summary>
        /// Получить список всех зажатых клавиш
        /// </summary>
        public IReadOnlyCollection<VK> GetPressedKeys()
        {
            lock (_lockObject)
            {
                return _pressedKeys.ToList().AsReadOnly();
            }
        }
    }
}

