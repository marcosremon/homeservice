using HomeService.Application.DataTransferObject.HomeAutomation.Sensor.RainSensor.CreateRainSensor;
using HomeService.Application.DataTransferObject.HomeAutomation.Sensor.RainSensor.GetRainingSensor;
using HomeService.Application.DataTransferObject.HomeAutomation.Sensor.RainSensor.PatchRainSensor;
using HomeService.Domain.Model.Entity;
using HomeService.Infraestructure.Persistence.Context;
using HomeService.Infraestructure.Persistence.Repository;
using HomeService.Transversal.Wrapper.Base;

namespace HomeService.Service.UnitTests.Repository
{
    // ExpireRainStatus no esta: usa ExecuteUpdate, que el proveedor InMemory no
    // soporta. Solo se puede probar contra PostgreSQL.
    public class RainSensorRepositoryTests : RepositoryTestBase
    {
        private const string _callOut = "terraza";
        private const string _deviceName = "lluvia-terraza";
        private const string _deviceType = "rain_sensor";

        #region _createRequest
        private static CreateRainSensorRequest _createRequest(bool isRaining) => new CreateRainSensorRequest
        {
            CallOut = _callOut,
            DeviceName = _deviceName,
            DeviceType = _deviceType,
            Model = "FC-37",
            Manufacturer = "generic",
            MacAddress = "EE:EE:EE:EE:EE:EE",
            AdcValue = 1200,
            WetnessPercent = 70,
            IsRaining = isRaining,
        };
        #endregion

        #region _patchRequest
        private static PatchRainSensorRequest _patchRequest(bool isRaining) => new PatchRainSensorRequest
        {
            CallOut = _callOut,
            DeviceName = _deviceName,
            DeviceType = _deviceType,
            AdcValue = 900,
            WetnessPercent = 80,
            IsRaining = isRaining,
        };
        #endregion

        #region _seedSensor
        private RainSensor _seedSensor(RainSensor rainSensor, string deviceName = _deviceName)
        {
            Device device = SeedDevice(_callOut, deviceName, _deviceType);
            rainSensor.DeviceId = device.DeviceId;

            return Seed(rainSensor);
        }
        #endregion

        #region CreateRainSensor_Raining_SavesMeasureAndLastRain
        [Fact]
        public async Task CreateRainSensor_Raining_SavesMeasureAndLastRain()
        {
            DateTime before = DateTime.UtcNow;
            CreateRainSensorResponse response = await new RainSensorRepository(NewContext()).CreateRainSensor(_createRequest(isRaining: true));
            DateTime after = DateTime.UtcNow;

            Assert.True(response.IsSuccess);
            Assert.Equal(ResponseCodes.CREATED, response.ResponseCode);

            ApplicationDbContext context = NewContext();
            Device device = Assert.Single(context.Devices);
            RainSensor rainSensor = Assert.Single(context.RainSensors);

            Assert.Equal(_callOut, Assert.Single(context.HouseZones).Callout);
            Assert.Equal("FC-37", device.Model);
            Assert.Equal(device.DeviceId, rainSensor.DeviceId);
            Assert.Equal(1200, rainSensor.AdcValue);
            Assert.Equal(70, rainSensor.WetnessPercent);
            Assert.True(rainSensor.IsRaining);
            AssertDatabaseDate(rainSensor.MeasureAt, before, after);
            Assert.Equal(rainSensor.MeasureAt, rainSensor.LastDetectedRain);
        }
        #endregion

        #region CreateRainSensor_Dry_LastRainIsEmpty
        [Fact]
        public async Task CreateRainSensor_Dry_LastRainIsEmpty()
        {
            await new RainSensorRepository(NewContext()).CreateRainSensor(_createRequest(isRaining: false));

            RainSensor rainSensor = Assert.Single(NewContext().RainSensors);
            Assert.False(rainSensor.IsRaining);
            Assert.NotEqual(DateTime.MinValue, rainSensor.MeasureAt);
            Assert.Equal(DateTime.MinValue, rainSensor.LastDetectedRain);
        }
        #endregion

        #region CreateRainSensor_ExistingDevice_Conflict
        [Fact]
        public async Task CreateRainSensor_ExistingDevice_Conflict()
        {
            SeedDevice(_callOut, _deviceName, _deviceType);

            CreateRainSensorResponse response = await new RainSensorRepository(NewContext()).CreateRainSensor(_createRequest(isRaining: true));

            Assert.False(response.IsSuccess);
            Assert.Equal(ResponseCodes.CONFLICT, response.ResponseCode);

            ApplicationDbContext context = NewContext();
            Assert.Single(context.Devices);
            Assert.Empty(context.RainSensors);
        }
        #endregion

        #region CreateRainSensor_SameNameInAnotherZone_IsAnotherDevice
        [Fact]
        public async Task CreateRainSensor_SameNameInAnotherZone_IsAnotherDevice()
        {
            SeedDevice("jardin", _deviceName, _deviceType);

            CreateRainSensorResponse response = await new RainSensorRepository(NewContext()).CreateRainSensor(_createRequest(isRaining: false));

            Assert.True(response.IsSuccess);
            Assert.Equal(2, NewContext().Devices.Count());
        }
        #endregion

        #region PatchRainSensor_UnknownZone_NotFound
        [Fact]
        public async Task PatchRainSensor_UnknownZone_NotFound()
        {
            PatchRainSensorResponse response = await new RainSensorRepository(NewContext()).PatchRainSensor(_patchRequest(isRaining: true));

            Assert.False(response.IsSuccess);
            Assert.Equal(ResponseCodes.NOT_FOUND, response.ResponseCode);
            Assert.False(response.RainStarted);
        }
        #endregion

        #region PatchRainSensor_UnknownDevice_NotFound
        [Fact]
        public async Task PatchRainSensor_UnknownDevice_NotFound()
        {
            SeedDevice(_callOut, "otro-sensor", _deviceType);

            PatchRainSensorResponse response = await new RainSensorRepository(NewContext()).PatchRainSensor(_patchRequest(isRaining: true));

            Assert.False(response.IsSuccess);
            Assert.Equal(ResponseCodes.NOT_FOUND, response.ResponseCode);
        }
        #endregion

        #region PatchRainSensor_DeviceWithoutSensor_NotFound
        [Fact]
        public async Task PatchRainSensor_DeviceWithoutSensor_NotFound()
        {
            SeedDevice(_callOut, _deviceName, _deviceType);

            PatchRainSensorResponse response = await new RainSensorRepository(NewContext()).PatchRainSensor(_patchRequest(isRaining: true));

            Assert.False(response.IsSuccess);
            Assert.Equal(ResponseCodes.NOT_FOUND, response.ResponseCode);
        }
        #endregion

        #region PatchRainSensor_DryToWet_RainStarts
        // Es lo que dispara la notificacion en RainSensorApplication.
        [Fact]
        public async Task PatchRainSensor_DryToWet_RainStarts()
        {
            _seedSensor(new RainSensor { IsRaining = false });

            DateTime before = DateTime.UtcNow;
            PatchRainSensorResponse response = await new RainSensorRepository(NewContext()).PatchRainSensor(_patchRequest(isRaining: true));
            DateTime after = DateTime.UtcNow;

            Assert.True(response.IsSuccess);
            Assert.Equal(ResponseCodes.OK, response.ResponseCode);
            Assert.True(response.RainStarted);

            RainSensor rainSensor = Assert.Single(NewContext().RainSensors);
            Assert.True(rainSensor.IsRaining);
            Assert.Equal(900, rainSensor.AdcValue);
            Assert.Equal(80, rainSensor.WetnessPercent);
            AssertDatabaseDate(rainSensor.MeasureAt, before, after);
            Assert.Equal(rainSensor.MeasureAt, rainSensor.LastDetectedRain);
        }
        #endregion

        #region PatchRainSensor_StillRaining_DoesNotStartAgain
        [Fact]
        public async Task PatchRainSensor_StillRaining_DoesNotStartAgain()
        {
            _seedSensor(new RainSensor { IsRaining = true, LastDetectedRain = new DateTime(2026, 11, 30, 10, 0, 0) });

            PatchRainSensorResponse response = await new RainSensorRepository(NewContext()).PatchRainSensor(_patchRequest(isRaining: true));

            Assert.True(response.IsSuccess);
            Assert.False(response.RainStarted);

            RainSensor rainSensor = Assert.Single(NewContext().RainSensors);
            Assert.Equal(rainSensor.MeasureAt, rainSensor.LastDetectedRain);
        }
        #endregion

        #region PatchRainSensor_WetToDry_KeepsLastRain
        [Fact]
        public async Task PatchRainSensor_WetToDry_KeepsLastRain()
        {
            DateTime lastRain = new DateTime(2026, 11, 30, 10, 0, 0);
            _seedSensor(new RainSensor { IsRaining = true, LastDetectedRain = lastRain });

            PatchRainSensorResponse response = await new RainSensorRepository(NewContext()).PatchRainSensor(_patchRequest(isRaining: false));

            Assert.True(response.IsSuccess);
            Assert.False(response.RainStarted);

            RainSensor rainSensor = Assert.Single(NewContext().RainSensors);
            Assert.False(rainSensor.IsRaining);
            Assert.Equal(lastRain, rainSensor.LastDetectedRain);
        }
        #endregion

        #region PatchRainSensor_DeviceData_OnlyOverwrittenWhenSent
        [Fact]
        public async Task PatchRainSensor_DeviceData_OnlyOverwrittenWhenSent()
        {
            _seedSensor(new RainSensor());

            await new RainSensorRepository(NewContext()).PatchRainSensor(_patchRequest(isRaining: false));

            Device unchanged = Assert.Single(NewContext().Devices);
            Assert.Equal("model-original", unchanged.Model);
            Assert.Equal("AA:AA:AA:AA:AA:AA", unchanged.MacAddress);

            PatchRainSensorRequest request = _patchRequest(isRaining: false);
            request.Model = "FC-28";
            request.MacAddress = "FF:FF:FF:FF:FF:FF";

            await new RainSensorRepository(NewContext()).PatchRainSensor(request);

            Device changed = Assert.Single(NewContext().Devices);
            Assert.Equal("FC-28", changed.Model);
            Assert.Equal("FF:FF:FF:FF:FF:FF", changed.MacAddress);
        }
        #endregion

        #region GetRainingSensor_ReturnsOnlyTheRainingOnes
        [Fact]
        public async Task GetRainingSensor_ReturnsOnlyTheRainingOnes()
        {
            RainSensor raining = _seedSensor(new RainSensor { IsRaining = true }, "lluvia-1");
            _seedSensor(new RainSensor { IsRaining = false }, "lluvia-2");

            GetRainingSensorResponse response = await new RainSensorRepository(NewContext()).GetRainingSensor();

            Assert.True(response.IsSuccess);
            Assert.Equal(ResponseCodes.OK, response.ResponseCode);
            Assert.Equal(raining.RainSensorId, Assert.Single(response.RainingSensors).RainSensorId);
            Assert.Equal("raining sensors count: 1", response.Message);
        }
        #endregion

        #region GetRainingSensor_NoneRaining_IsEmptyButOk
        [Fact]
        public async Task GetRainingSensor_NoneRaining_IsEmptyButOk()
        {
            GetRainingSensorResponse response = await new RainSensorRepository(NewContext()).GetRainingSensor();

            Assert.True(response.IsSuccess);
            Assert.Empty(response.RainingSensors);
        }
        #endregion
    }
}
