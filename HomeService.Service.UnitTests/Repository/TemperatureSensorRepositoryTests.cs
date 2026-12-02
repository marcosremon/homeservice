using HomeService.Application.DataTransferObject.HomeAutomation.Sensor.TemperatureSensor.CreateTemperatureSensor;
using HomeService.Application.DataTransferObject.HomeAutomation.Sensor.TemperatureSensor.PatchTemperatureSensor;
using HomeService.Domain.Model.Entity;
using HomeService.Infraestructure.Persistence.Context;
using HomeService.Infraestructure.Persistence.Repository;
using HomeService.Transversal.Wrapper.Base;

namespace HomeService.Service.UnitTests.Repository
{
    public class TemperatureSensorRepositoryTests : RepositoryTestBase
    {
        private const string _callOut = "cocina";
        private const string _deviceName = "temperatura-cocina";
        private const string _deviceType = "temperature_sensor";

        #region _createRequest
        private static CreateTemperatureSensorRequest _createRequest() => new CreateTemperatureSensorRequest
        {
            CallOut = _callOut,
            DeviceName = _deviceName,
            DeviceType = _deviceType,
            Model = "NTC",
            Manufacturer = "generic",
            MacAddress = "11:11:11:11:11:11",
            Temperature = 21.5,
            AdcVoltage = 1.65,
            MeasureAt = 1764670000,
        };
        #endregion

        #region _patchRequest
        private static PatchTemperatureSensorRequest _patchRequest() => new PatchTemperatureSensorRequest
        {
            CallOut = _callOut,
            DeviceName = _deviceName,
            DeviceType = _deviceType,
        };
        #endregion

        #region _seedSensor
        private TemperatureSensor _seedSensor()
        {
            Device device = SeedDevice(_callOut, _deviceName, _deviceType);

            return Seed(new TemperatureSensor { DeviceId = device.DeviceId, Temperature = 19.0, AdcVoltage = 1.5, MeasureAt = 1764660000 });
        }
        #endregion

        #region CreateTemperatureSensor_SavesZoneDeviceAndReadings
        [Fact]
        public async Task CreateTemperatureSensor_SavesZoneDeviceAndReadings()
        {
            CreateTemperatureSensorResponse response = await new TemperatureSensorRepository(NewContext()).CreateTemperatureSensor(_createRequest());

            Assert.True(response.IsSuccess);
            Assert.Equal(ResponseCodes.CREATED, response.ResponseCode);

            ApplicationDbContext context = NewContext();
            Device device = Assert.Single(context.Devices);
            TemperatureSensor temperatureSensor = Assert.Single(context.TemperatureSensors);

            Assert.Equal(_callOut, Assert.Single(context.HouseZones).Callout);
            Assert.Equal("NTC", device.Model);
            Assert.Equal(device.DeviceId, temperatureSensor.DeviceId);
            Assert.Equal(21.5, temperatureSensor.Temperature);
            Assert.Equal(1.65, temperatureSensor.AdcVoltage);
            Assert.Equal(1764670000, temperatureSensor.MeasureAt);
        }
        #endregion

        #region CreateTemperatureSensor_ExistingDevice_Conflict
        [Fact]
        public async Task CreateTemperatureSensor_ExistingDevice_Conflict()
        {
            SeedDevice(_callOut, _deviceName, _deviceType);

            CreateTemperatureSensorResponse response = await new TemperatureSensorRepository(NewContext()).CreateTemperatureSensor(_createRequest());

            Assert.False(response.IsSuccess);
            Assert.Equal(ResponseCodes.CONFLICT, response.ResponseCode);

            ApplicationDbContext context = NewContext();
            Assert.Single(context.Devices);
            Assert.Empty(context.TemperatureSensors);
        }
        #endregion

        #region CreateTemperatureSensor_ExistingZone_IsReused
        [Fact]
        public async Task CreateTemperatureSensor_ExistingZone_IsReused()
        {
            SeedDevice(_callOut, "otro-dispositivo", "light");

            CreateTemperatureSensorResponse response = await new TemperatureSensorRepository(NewContext()).CreateTemperatureSensor(_createRequest());

            Assert.True(response.IsSuccess);

            ApplicationDbContext context = NewContext();
            Assert.Single(context.HouseZones);
            Assert.Equal(2, context.Devices.Count());
        }
        #endregion

        #region PatchTemperatureSensor_UnknownZone_NotFound
        [Fact]
        public async Task PatchTemperatureSensor_UnknownZone_NotFound()
        {
            PatchTemperatureSensorResponse response = await new TemperatureSensorRepository(NewContext()).PatchTemperatureSensor(_patchRequest());

            Assert.False(response.IsSuccess);
            Assert.Equal(ResponseCodes.NOT_FOUND, response.ResponseCode);
        }
        #endregion

        #region PatchTemperatureSensor_UnknownDevice_NotFound
        [Fact]
        public async Task PatchTemperatureSensor_UnknownDevice_NotFound()
        {
            SeedDevice(_callOut, "otro-sensor", _deviceType);

            PatchTemperatureSensorResponse response = await new TemperatureSensorRepository(NewContext()).PatchTemperatureSensor(_patchRequest());

            Assert.False(response.IsSuccess);
            Assert.Equal(ResponseCodes.NOT_FOUND, response.ResponseCode);
        }
        #endregion

        #region PatchTemperatureSensor_DeviceWithoutSensor_NotFound
        [Fact]
        public async Task PatchTemperatureSensor_DeviceWithoutSensor_NotFound()
        {
            SeedDevice(_callOut, _deviceName, _deviceType);

            PatchTemperatureSensorResponse response = await new TemperatureSensorRepository(NewContext()).PatchTemperatureSensor(_patchRequest());

            Assert.False(response.IsSuccess);
            Assert.Equal(ResponseCodes.NOT_FOUND, response.ResponseCode);
        }
        #endregion

        #region PatchTemperatureSensor_WithoutReadings_KeepsPreviousOnes
        // Las lecturas son opcionales: lo que no llega no se pisa.
        [Fact]
        public async Task PatchTemperatureSensor_WithoutReadings_KeepsPreviousOnes()
        {
            _seedSensor();

            PatchTemperatureSensorResponse response = await new TemperatureSensorRepository(NewContext()).PatchTemperatureSensor(_patchRequest());

            Assert.True(response.IsSuccess);
            Assert.Equal(ResponseCodes.OK, response.ResponseCode);

            ApplicationDbContext context = NewContext();
            TemperatureSensor temperatureSensor = Assert.Single(context.TemperatureSensors);
            Assert.Equal(19.0, temperatureSensor.Temperature);
            Assert.Equal(1.5, temperatureSensor.AdcVoltage);
            Assert.Equal(1764660000, temperatureSensor.MeasureAt);

            Device device = Assert.Single(context.Devices);
            Assert.Equal("model-original", device.Model);
            Assert.Equal("AA:AA:AA:AA:AA:AA", device.MacAddress);
        }
        #endregion

        #region PatchTemperatureSensor_WithReadings_OverwritesThem
        [Fact]
        public async Task PatchTemperatureSensor_WithReadings_OverwritesThem()
        {
            _seedSensor();

            PatchTemperatureSensorRequest request = _patchRequest();
            request.Temperature = 0.0;
            request.AdcVoltage = 2.1;
            request.MeasureAt = 1764680000;
            request.Model = "DS18B20";
            request.MacAddress = "22:22:22:22:22:22";

            await new TemperatureSensorRepository(NewContext()).PatchTemperatureSensor(request);

            ApplicationDbContext context = NewContext();
            TemperatureSensor temperatureSensor = Assert.Single(context.TemperatureSensors);
            Assert.Equal(0.0, temperatureSensor.Temperature);
            Assert.Equal(2.1, temperatureSensor.AdcVoltage);
            Assert.Equal(1764680000, temperatureSensor.MeasureAt);

            Device device = Assert.Single(context.Devices);
            Assert.Equal("DS18B20", device.Model);
            Assert.Equal("22:22:22:22:22:22", device.MacAddress);
        }
        #endregion
    }
}
