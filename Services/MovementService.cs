using System;
using System.Threading.Tasks;
using RobloxResourceMacro.Core;
using RobloxResourceMacro.Models;

namespace RobloxResourceMacro.Services
{
    /// <summary>
    /// Сервис для управления движением персонажа к ресурсу
    /// </summary>
    public class MovementService
    {
        private readonly KeyboardController _keyboardController;
        
        /// <summary>
        /// Порог расстояния, при котором считается что мы достигли ресурса (в пикселях)
        /// </summary>
        public int ReachedThreshold { get; set; } = 50;

        /// <summary>
        /// Минимальный размер объекта для считания его достигнутым
        /// Большой размер = объект близко
        /// </summary>
        public int MinObjectSizeForReached { get; set; } = 100;

        public MovementService(KeyboardController keyboardController)
        {
            _keyboardController = keyboardController;
        }

        /// <summary>
        /// Подойти к ресурсу на основе результата детекции
        /// </summary>
        /// <param name="detectionResult">Результат детекции ресурса</param>
        /// <param name="screenWidth">Ширина экрана</param>
        /// <param name="screenHeight">Высота экрана</param>
        /// <returns>True если достигли ресурса, False если еще движемся</returns>
        public bool MoveTowardsResource(DetectionResult detectionResult, int screenWidth, int screenHeight)
        {
            if (!detectionResult.Found)
            {
                // Ресурс не найден - останавливаемся
                _keyboardController.StopMovement();
                return false;
            }

            // Проверяем, достигли ли мы ресурса
            if (HasReachedResource(detectionResult))
            {
                _keyboardController.StopMovement();
                return true;
            }

            // Вычисляем направление к ресурсу
            int centerX = screenWidth / 2;
            int centerY = screenHeight / 2;

            int deltaX = detectionResult.CenterX - centerX;
            int deltaY = detectionResult.CenterY - centerY;

            // Вычисляем угол к объекту
            // В Roblox: камера смотрит в центр экрана
            // Если объект справа от центра - нужно повернуть камеру вправо и идти вперед
            // Но т.к. мы не управляем камерой напрямую, используем WASD относительно экрана

            double angleToResource = Math.Atan2(-deltaY, deltaX) * (180.0 / Math.PI);
            if (angleToResource < 0) angleToResource += 360;

            // Определяем, насколько объект смещен от центра
            int horizontalOffset = Math.Abs(deltaX);
            int verticalOffset = Math.Abs(deltaY);

            // Стратегия движения:
            // 1. Если объект в центре (по горизонтали) - идем вперед
            // 2. Если объект справа - идем вперед-вправо
            // 3. Если объект слева - идем вперед-влево
            
            const int centerTolerance = 100; // Пикселей от центра, считается "по центру"

            if (horizontalOffset < centerTolerance && verticalOffset < centerTolerance)
            {
                // Объект в центре - идем вперед
                _keyboardController.StopMovement();
                _keyboardController.MoveForward(hold: true);
            }
            else if (horizontalOffset < centerTolerance)
            {
                // Объект по центру горизонтали
                if (deltaY < 0)
                {
                    // Объект выше центра - идем вперед
                    _keyboardController.StopMovement();
                    _keyboardController.MoveForward(hold: true);
                }
                else
                {
                    // Объект ниже центра - тоже идем вперед (обычно в Roblox объекты на земле)
                    _keyboardController.StopMovement();
                    _keyboardController.MoveForward(hold: true);
                }
            }
            else
            {
                // Объект смещен по горизонтали - нужно корректировать направление
                _keyboardController.StopMovement();

                if (deltaX > 0)
                {
                    // Объект справа - идем вперед-вправо
                    _keyboardController.MoveForward(hold: true);
                    _keyboardController.MoveRight(hold: true);
                }
                else
                {
                    // Объект слева - идем вперед-влево
                    _keyboardController.MoveForward(hold: true);
                    _keyboardController.MoveLeft(hold: true);
                }
            }

            return false;
        }

        /// <summary>
        /// Проверить, достигли ли мы ресурса
        /// Используем два критерия:
        /// 1. Расстояние от центра экрана (близко к центру)
        /// 2. Размер объекта на экране (большой размер = близко к нам)
        /// </summary>
        private bool HasReachedResource(DetectionResult detectionResult)
        {
            // Критерий 1: Объект близко к центру экрана
            bool closeToCenter = detectionResult.DistanceFromCenter < ReachedThreshold;

            // Критерий 2: Объект достаточно большой (близко к нам)
            int objectSize = detectionResult.BoundingBox.Width * detectionResult.BoundingBox.Height;
            bool objectIsBigEnough = objectSize > MinObjectSizeForReached;

            // Достигли, если выполнены оба условия
            return closeToCenter && objectIsBigEnough;
        }

        /// <summary>
        /// Остановить движение
        /// </summary>
        public void Stop()
        {
            _keyboardController.StopMovement();
        }

        /// <summary>
        /// Обойти препятствие (если застряли)
        /// </summary>
        public async Task NavigateAroundObstacle()
        {
            // Простая стратегия обхода:
            // 1. Отойти назад
            // 2. Попробовать обойти справа
            // 3. Продолжить движение

            _keyboardController.StopMovement();
            
            // Отойти назад
            _keyboardController.MoveBackward(hold: true);
            await Task.Delay(500);
            _keyboardController.StopMovement();

            // Сдвинуться вправо
            _keyboardController.MoveRight(hold: true);
            await Task.Delay(700);
            _keyboardController.StopMovement();

            // Попробовать идти вперед
            _keyboardController.MoveForward(hold: true);
            await Task.Delay(500);
            _keyboardController.StopMovement();
        }

        /// <summary>
        /// Вычислить рекомендуемую скорость движения на основе расстояния
        /// Возвращает время удержания клавиши в миллисекундах
        /// </summary>
        public int CalculateMovementDuration(int distance)
        {
            // Чем дальше объект, тем дольше держим клавишу
            // Близко (< 100px) - короткие нажатия по 100ms
            // Средне (100-300px) - средние нажатия по 200ms
            // Далеко (> 300px) - длинные нажатия по 300ms

            if (distance < 100)
                return 100;
            else if (distance < 300)
                return 200;
            else
                return 300;
        }
    }
}

