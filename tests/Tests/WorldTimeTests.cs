using System.Linq;
using ToruVox.Core.API;
using ToruVox.Core.World;
using ToruVox.Tests.Harness;
using Xunit;

namespace ToruVox.Tests
{
    public class WorldTimeTests
    {
        [Fact]
        public void WorldTime_AdvancesThroughDayAndNight_AndEmitsEvents()
        {
            using var sim = new SimulationTestHarness(surfaceY: 27);

            long initialTicks = sim.Session.Time.TotalTicks;

            // Прокручиваем 100 тиков (5 секунд симуляции, должно прийти 5 событий WorldTimeEvent — каждые 20 тиков)
            sim.StepTicks(100);

            Assert.Equal(initialTicks + 100, sim.Session.Time.TotalTicks);

            var timeEvents = sim.CapturedEvents.OfType<WorldTimeEvent>().ToList();
            Assert.True(timeEvents.Count >= 5, $"Ожидалось минимум 5 событий WorldTimeEvent за 100 тиков, получено: {timeEvents.Count}");

            // Проверяем, что угол солнца меняется между событиями
            Assert.NotEqual(timeEvents.First().SunAngleRadians, timeEvents.Last().SunAngleRadians);
        }

        [Fact]
        public void WorldTime_FullDayCycle_ChangesSunIntensityBetweenDayAndNight()
        {
            var time = new WorldTime();

            // Собираем минимальную и максимальную яркость солнца за полные сутки (24000 тиков)
            float minIntensity = float.MaxValue;
            float maxIntensity = float.MinValue;

            for (int tick = 0; tick < WorldTime.TicksPerDay; tick += 100)
            {
                time.SetTimeOfDay(tick);
                float intensity = time.GetSunIntensity();
                if (intensity < minIntensity) minIntensity = intensity;
                if (intensity > maxIntensity) maxIntensity = intensity;
            }

            Assert.True(maxIntensity > 0.8f, $"Днём яркость солнца должна быть высокой (>0.8), получено: {maxIntensity}");
            Assert.True(minIntensity < 0.3f, $"Ночью яркость солнца должна падать (<0.3), получено: {minIntensity}");
        }
    }
}
