using System;

namespace ToruVox.Core.World
{
    /// <summary>
    /// Система игрового времени суток
    /// </summary>
    public sealed class WorldTime
    {
        public const long TicksPerDay = 24000; // 20 TPS = 20 минут на игровые сутки

        public long TotalTicks { get; private set; }
        public long TimeOfDay => TotalTicks % TicksPerDay;
        public float NormalizedTime => (float)TimeOfDay / TicksPerDay;

        /// <summary>
        /// Продвинуть игровое время на заданное количество тиков
        /// </summary>
        /// <param name="ticks">Количество тиков для продвижения</param>
        public void Advance(long ticks = 1)
        {
            TotalTicks += ticks;
        }

        /// <summary>
        /// Установить игровое время суток
        /// </summary>
        /// <param name="timeOfDay">Время суток (в тиках)</param>
        public void SetTimeOfDay(long timeOfDay)
        {
            TotalTicks = timeOfDay;
        }

        /// <summary>
        /// Получить интенсивность солнца (0.15f .. 1.0f)
        /// </summary>
        public float GetSunIntensity()
        {
            // Преобразуем время суток в угол от 0 до 2π
            double angle = (TimeOfDay / (double)TicksPerDay) * 2.0 * System.Math.PI;
            
            // Вычисляем интенсивность солнца с плавным переходом
            // Минимальная интенсивность ночью - 0.15f, максимальная днём - 1.0f
            float intensity = (float)(System.Math.Sin(angle) * 0.425f + 0.575f);
            
            // Ограничиваем значения от 0.15 до 1.0
            return (float)System.Math.Max(0.15, System.Math.Min(1.0, intensity));
        }

        /// <summary>
        /// Получить угол солнца в радианах для вращения DirectionalLight3D
        /// </summary>
        public float GetSunAngleRadians()
        {
            // Преобразуем время суток в угол от 0 до 2π
            return (float)((TimeOfDay / (double)TicksPerDay) * 2.0 * System.Math.PI);
        }
    }
}