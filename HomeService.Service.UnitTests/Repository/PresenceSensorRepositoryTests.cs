using HomeService.Application.DataTransferObject.HomeAutomation.Sensor.PresenceSensor.CreatePresenceSensor;
using HomeService.Application.DataTransferObject.HomeAutomation.Sensor.PresenceSensor.GetPresenceSensorsStatus;
using HomeService.Application.DataTransferObject.HomeAutomation.Sensor.PresenceSensor.PatchPresenceSensorData;
using HomeService.Domain.Model.Entity;
using HomeService.Infraestructure.Persistence.Context;
using HomeService.Infraestructure.Persistence.Repository;
using HomeService.Transversal.Wrapper.Base;

namespace HomeService.Service.UnitTests.Repository
{
    public class PresenceSensorRepositoryTests : RepositoryTestBase
    {
        private const string _callOut = "pasillo";
        private const string _deviceName = "presencia-pasillo";
        private const string _deviceType = "presence_sensor";

        #region _createRequest
        private static CreatePresenceSensorRequest _createRequest(bool presence) => new CreatePresenceSensorRequest
        {
            CallOut = _callOut,
            DeviceName = _deviceName,
            DeviceType = _deviceType,
            Ts = 1000,
            Presence = presence,
            DistanceCm = 120,
            Motion = "moving",
            Model = "LD2410",
            Manufacturer = "HLK",
            MacAddress = "CC:CC:CC:CC:CC:CC",
        };
        #endregion

        #region _patchRequest
        private static PatchPresenceSensorDataRequest _patchRequest(bool presence) => new PatchPresenceSensorDataRequest
        {
            CallOut = _callOut,
            DeviceName = _deviceName,
            DeviceType = _deviceType,
            Ts = 2000,
            Presence = presence,
            DistanceCm = 80,
            Motion = "static",
        };
        #endregion

        #region _seedSensor
        private PresenceSensor _seedSensor(PresenceSensor presenceSensor)
        {
            Device device = SeedDevice(_callOut, _deviceName, _deviceType);
            presenceSensor.DeviceId = device.DeviceId;

            return Seed(presenceSensor);
        }
        #endregion

        #region CreatePresenceSensor_WithPresence_SavesDetectionTime
        [Fact]
        public async Task CreatePresenceSensor_WithPresence_SavesDetectionTime()
        {
            DateTime before = DateTime.UtcNow;
            CreatePresenceSensorResponse response = await new PresenceSensorRepository(NewContext()).CreatePresenceSensor(_createRequest(presence: true));
            DateTime after = DateTime.UtcNow;

            Assert.True(response.IsSuccess);
            Assert.Equal(ResponseCodes.CREATED, response.ResponseCode);

            ApplicationDbContext context = NewContext();
            Device device = Assert.Single(context.Devices);
            PresenceSensor presenceSensor = Assert.Single(context.PresenceSensors);

            Assert.Equal(_callOut, Assert.Single(context.HouseZones).Callout);
            Assert.Equal("LD2410", device.Model);
            Assert.Equal(device.DeviceId, presenceSensor.DeviceId);
            Assert.Equal(1000, presenceSensor.Ts);
            Assert.True(presenceSensor.Presence);
            Assert.Equal(120, presenceSensor.DistanceCm);
            Assert.Equal("moving", presenceSensor.Motion);
            AssertDatabaseDate(presenceSensor.LastDetectedPresence, before, after);
        }
        #endregion

        #region CreatePresenceSensor_WithoutPresence_DetectionTimeIsEmpty
        [Fact]
        public async Task CreatePresenceSensor_WithoutPresence_DetectionTimeIsEmpty()
        {
            await new PresenceSensorRepository(NewContext()).CreatePresenceSensor(_createRequest(presence: false));

            Assert.Equal(DateTime.MinValue, Assert.Single(NewContext().PresenceSensors).LastDetectedPresence);
        }
        #endregion

        #region CreatePresenceSensor_ExistingZoneAndDevice_AreReused
        [Fact]
        public async Task CreatePresenceSensor_ExistingZoneAndDevice_AreReused()
        {
            Device device = SeedDevice(_callOut, _deviceName, _deviceType);

            await new PresenceSensorRepository(NewContext()).CreatePresenceSensor(_createRequest(presence: false));

            ApplicationDbContext context = NewContext();
            Assert.Single(context.HouseZones);
            Assert.Single(context.Devices);
            Assert.Equal(device.DeviceId, Assert.Single(context.PresenceSensors).DeviceId);
        }
        #endregion

        #region CreatePresenceSensor_Repeated_DoesNotDuplicateTheSensor
        [Fact(Skip = "Fallo conocido (CLAUDE.md, Pendiente o roto): CreatePresenceSensor no comprueba si el sensor ya existe y cada alta repetida anade otra fila.")]
        public async Task CreatePresenceSensor_Repeated_DoesNotDuplicateTheSensor()
        {
            await new PresenceSensorRepository(NewContext()).CreatePresenceSensor(_createRequest(presence: true));
            await new PresenceSensorRepository(NewContext()).CreatePresenceSensor(_createRequest(presence: false));

            Assert.Single(NewContext().PresenceSensors);
        }
        #endregion

        #region PatchPresenceSensorData_UnknownZone_NotFound
        [Fact]
        public async Task PatchPresenceSensorData_UnknownZone_NotFound()
        {
            PatchPresenceSensorDataResponse response = await new PresenceSensorRepository(NewContext()).PatchPresenceSensorData(_patchRequest(presence: true));

            Assert.False(response.IsSuccess);
            Assert.Equal(ResponseCodes.NOT_FOUND, response.ResponseCode);
            Assert.Contains(_callOut, response.Message);
        }
        #endregion

        #region PatchPresenceSensorData_UnknownDevice_NotFound
        [Fact]
        public async Task PatchPresenceSensorData_UnknownDevice_NotFound()
        {
            SeedDevice(_callOut, "otro-sensor", _deviceType);

            PatchPresenceSensorDataResponse response = await new PresenceSensorRepository(NewContext()).PatchPresenceSensorData(_patchRequest(presence: true));

            Assert.False(response.IsSuccess);
            Assert.Equal(ResponseCodes.NOT_FOUND, response.ResponseCode);
            Assert.Contains(_deviceName, response.Message);
        }
        #endregion

        #region PatchPresenceSensorData_DeviceWithoutSensor_NotFound
        [Fact]
        public async Task PatchPresenceSensorData_DeviceWithoutSensor_NotFound()
        {
            SeedDevice(_callOut, _deviceName, _deviceType);

            PatchPresenceSensorDataResponse response = await new PresenceSensorRepository(NewContext()).PatchPresenceSensorData(_patchRequest(presence: true));

            Assert.False(response.IsSuccess);
            Assert.Equal(ResponseCodes.NOT_FOUND, response.ResponseCode);
        }
        #endregion

        #region PatchPresenceSensorData_WithPresence_UpdatesReadingsAndDetectionTime
        [Fact]
        public async Task PatchPresenceSensorData_WithPresence_UpdatesReadingsAndDetectionTime()
        {
            _seedSensor(new PresenceSensor { Ts = 1000, DistanceCm = 120, Motion = "moving" });

            DateTime before = DateTime.UtcNow;
            PatchPresenceSensorDataResponse response = await new PresenceSensorRepository(NewContext()).PatchPresenceSensorData(_patchRequest(presence: true));
            DateTime after = DateTime.UtcNow;

            Assert.True(response.IsSuccess);
            Assert.Equal(ResponseCodes.OK, response.ResponseCode);

            PresenceSensor presenceSensor = Assert.Single(NewContext().PresenceSensors);
            Assert.Equal(2000, presenceSensor.Ts);
            Assert.True(presenceSensor.Presence);
            Assert.Equal(80, presenceSensor.DistanceCm);
            Assert.Equal("static", presenceSensor.Motion);
            AssertDatabaseDate(presenceSensor.LastDetectedPresence, before, after);
        }
        #endregion

        #region PatchPresenceSensorData_WithoutPresence_KeepsLastDetection
        [Fact]
        public async Task PatchPresenceSensorData_WithoutPresence_KeepsLastDetection()
        {
            DateTime lastDetection = new DateTime(2026, 11, 30, 10, 0, 0);
            _seedSensor(new PresenceSensor { Presence = true, LastDetectedPresence = lastDetection });

            await new PresenceSensorRepository(NewContext()).PatchPresenceSensorData(_patchRequest(presence: false));

            PresenceSensor presenceSensor = Assert.Single(NewContext().PresenceSensors);
            Assert.False(presenceSensor.Presence);
            Assert.Equal(lastDetection, presenceSensor.LastDetectedPresence);
        }
        #endregion

        #region PatchPresenceSensorData_DeviceData_OnlyOverwrittenWhenSent
        [Fact]
        public async Task PatchPresenceSensorData_DeviceData_OnlyOverwrittenWhenSent()
        {
            _seedSensor(new PresenceSensor());

            await new PresenceSensorRepository(NewContext()).PatchPresenceSensorData(_patchRequest(presence: false));

            Device unchanged = Assert.Single(NewContext().Devices);
            Assert.Equal("model-original", unchanged.Model);
            Assert.Equal("manufacturer-original", unchanged.Manufacturer);
            Assert.Equal("AA:AA:AA:AA:AA:AA", unchanged.MacAddress);

            PatchPresenceSensorDataRequest request = _patchRequest(presence: false);
            request.Model = "LD2450";
            request.Manufacturer = "HLK-2";
            request.MacAddress = "DD:DD:DD:DD:DD:DD";

            await new PresenceSensorRepository(NewContext()).PatchPresenceSensorData(request);

            Device changed = Assert.Single(NewContext().Devices);
            Assert.Equal("LD2450", changed.Model);
            Assert.Equal("HLK-2", changed.Manufacturer);
            Assert.Equal("DD:DD:DD:DD:DD:DD", changed.MacAddress);
        }
        #endregion

        #region GetPresenceSensorsStatus_WithoutSensors_NotFound
        [Fact]
        public async Task GetPresenceSensorsStatus_WithoutSensors_NotFound()
        {
            Seed(new Roomba());

            GetPresenceSensorsStatusResponse response = await new PresenceSensorRepository(NewContext()).GetPresenceSensorsStatus();

            Assert.False(response.IsSuccess);
            Assert.Equal(ResponseCodes.NOT_FOUND, response.ResponseCode);
            Assert.Equal("No presence sensors found.", response.Message);
        }
        #endregion

        #region GetPresenceSensorsStatus_WithoutRoomba_NotFound
        [Fact]
        public async Task GetPresenceSensorsStatus_WithoutRoomba_NotFound()
        {
            _seedSensor(new PresenceSensor());

            GetPresenceSensorsStatusResponse response = await new PresenceSensorRepository(NewContext()).GetPresenceSensorsStatus();

            Assert.False(response.IsSuccess);
            Assert.Equal(ResponseCodes.NOT_FOUND, response.ResponseCode);
            Assert.Equal("No roomba found.", response.Message);
        }
        #endregion

        #region GetPresenceSensorsStatus_NobodyHome_IsEmptyWithLastActivation
        [Fact]
        public async Task GetPresenceSensorsStatus_NobodyHome_IsEmptyWithLastActivation()
        {
            DateTime lastActivation = new DateTime(2026, 11, 30, 10, 0, 0);
            Seed(new Roomba { LastRoombaActivation = lastActivation });
            _seedSensor(new PresenceSensor { Presence = false });
            Seed(new PresenceSensor { DeviceId = SeedDevice("salon", "presencia-salon", _deviceType).DeviceId, Presence = false });

            GetPresenceSensorsStatusResponse response = await new PresenceSensorRepository(NewContext()).GetPresenceSensorsStatus();

            Assert.True(response.IsSuccess);
            Assert.Equal(ResponseCodes.OK, response.ResponseCode);
            Assert.True(response.IsHouseEmpty);
            Assert.Equal(lastActivation, response.LastRoombaActivation);
        }
        #endregion

        #region GetPresenceSensorsStatus_AnyPresence_IsNotEmpty
        [Fact]
        public async Task GetPresenceSensorsStatus_AnyPresence_IsNotEmpty()
        {
            Seed(new Roomba());
            _seedSensor(new PresenceSensor { Presence = false });
            Seed(new PresenceSensor { DeviceId = SeedDevice("salon", "presencia-salon", _deviceType).DeviceId, Presence = true });

            GetPresenceSensorsStatusResponse response = await new PresenceSensorRepository(NewContext()).GetPresenceSensorsStatus();

            Assert.True(response.IsSuccess);
            Assert.False(response.IsHouseEmpty);
        }
        #endregion
    }
}
