using FluentAssertions;
using NINA.Equipment.Equipment.MyWeatherData;
using NUnit.Framework;

namespace NINA.Plugins.PolarAlignment.Test {
    [TestFixture]
    public class RefractionParametersTest {
        [TestCase(0.0, 0.0)]
        [TestCase(20.0, 0.2)]
        [TestCase(80.0, 0.8)]
        [TestCase(100.0, 1.0)]
        public void GetRefractionParameters_ConvertsWeatherHumidityPercentToFraction(double weatherHumidityPercent, double expectedRelativeHumidity) {
            var info = new WeatherDataInfo {
                Connected = true,
                Pressure = 1005,
                Temperature = 7,
                Humidity = weatherHumidityPercent
            };

            var parameters = RefractionParameters.GetRefractionParameters(info, 0.574);

            parameters.PressureHPa.Should().Be(1005);
            parameters.Temperature.Should().Be(7);
            parameters.RelativeHumidity.Should().BeApproximately(expectedRelativeHumidity, 1e-12);
            parameters.Wavelength.Should().Be(0.574);
        }

        [TestCase(double.NaN)]
        [TestCase(-1.0)]
        [TestCase(100.1)]
        [TestCase(double.PositiveInfinity)]
        public void GetRefractionParameters_InvalidHumidity_FallsBackToStandardHumidity(double invalidHumidity) {
            var info = new WeatherDataInfo {
                Connected = true,
                Pressure = 1005,
                Temperature = 7,
                Humidity = invalidHumidity
            };

            var parameters = RefractionParameters.GetRefractionParameters(info);

            parameters.RelativeHumidity.Should().Be(0.0);
        }

        [Test]
        public void GetRefractionParameters_DisconnectedWeather_ReturnsStandardParameters() {
            var info = new WeatherDataInfo {
                Connected = false,
                Pressure = 990,
                Temperature = 2,
                Humidity = 80
            };

            var parameters = RefractionParameters.GetRefractionParameters(info);

            parameters.PressureHPa.Should().Be(1013.25);
            parameters.Temperature.Should().Be(15);
            parameters.RelativeHumidity.Should().Be(0.0);
            parameters.Wavelength.Should().Be(0.55);
        }
    }
}
