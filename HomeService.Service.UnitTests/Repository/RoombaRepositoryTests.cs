using HomeService.Application.DataTransferObject.Roomba.CreateRoomba;
using HomeService.Application.DataTransferObject.Roomba.PatchRoombaState;
using HomeService.Domain.Model.Entity;
using HomeService.Domain.Model.Enum.Roomba;
using HomeService.Infraestructure.Persistence.Context;
using HomeService.Infraestructure.Persistence.Repository;
using HomeService.Transversal.Wrapper.Base;

namespace HomeService.Service.UnitTests.Repository
{
    public class RoombaRepositoryTests : RepositoryTestBase
    {
        #region _createRequest
        private static CreateRoombaRequest _createRequest() => new CreateRoombaRequest
        {
            CallOut = "salon",
            DeviceName = "roomba",
            DeviceType = "roomba",
            Model = "i7",
            Manufacturer = "iRobot",
            MacAddress = "BB:BB:BB:BB:BB:BB",
        };
        #endregion

        #region _seedRoomba
        private Roomba _seedRoomba(Roomba roomba)
        {
            Device device = SeedDevice("salon", "roomba", "roomba");
            roomba.DeviceId = device.DeviceId;

            return Seed(roomba);
        }
        #endregion

        #region CreateRoomba_SavesZoneDeviceAndRoomba
        [Fact]
        public async Task CreateRoomba_SavesZoneDeviceAndRoomba()
        {
            CreateRoombaResponse response = await new RoombaRepository(NewContext()).CreateRoomba(_createRequest());

            Assert.True(response.IsSuccess);
            Assert.Equal(ResponseCodes.CREATED, response.ResponseCode);

            ApplicationDbContext context = NewContext();
            HouseZone houseZone = Assert.Single(context.HouseZones);
            Device device = Assert.Single(context.Devices);
            Roomba roomba = Assert.Single(context.Roombas);

            Assert.Equal("salon", houseZone.Callout);
            Assert.Equal(houseZone.HouseZoneId, device.HouseZoneId);
            Assert.Equal("i7", device.Model);
            Assert.Equal("iRobot", device.Manufacturer);
            Assert.Equal("BB:BB:BB:BB:BB:BB", device.MacAddress);
            Assert.Equal(device.DeviceId, roomba.DeviceId);
        }
        #endregion

        #region CreateRoomba_ExistingZoneAndDevice_AreReused
        [Fact]
        public async Task CreateRoomba_ExistingZoneAndDevice_AreReused()
        {
            Device device = SeedDevice("salon", "roomba", "roomba");

            CreateRoombaResponse response = await new RoombaRepository(NewContext()).CreateRoomba(_createRequest());

            Assert.True(response.IsSuccess);

            ApplicationDbContext context = NewContext();
            Assert.Single(context.HouseZones);
            Assert.Single(context.Devices);
            Assert.Equal(device.DeviceId, Assert.Single(context.Roombas).DeviceId);
        }
        #endregion

        #region CreateRoomba_SecondRoomba_IsRejected
        // Solo hay un roomba en casa.
        [Fact]
        public async Task CreateRoomba_SecondRoomba_IsRejected()
        {
            _seedRoomba(new Roomba());

            CreateRoombaRequest request = _createRequest();
            request.DeviceName = "otra-roomba";

            CreateRoombaResponse response = await new RoombaRepository(NewContext()).CreateRoomba(request);

            Assert.False(response.IsSuccess);
            Assert.Equal(ResponseCodes.ANY_ROOMBA_EXIST, response.ResponseCode);

            ApplicationDbContext context = NewContext();
            Assert.Single(context.Roombas);
            Assert.Single(context.Devices);
        }
        #endregion

        #region PatchRoombaState_WithoutRoomba_NotFound
        [Fact]
        public async Task PatchRoombaState_WithoutRoomba_NotFound()
        {
            PatchRoombaStateResponse response = await new RoombaRepository(NewContext()).PatchRoombaState(new PatchRoombaStateRequest());

            Assert.False(response.IsSuccess);
            Assert.Equal(ResponseCodes.NOT_FOUND, response.ResponseCode);
        }
        #endregion

        #region PatchRoombaState_Activation_SavesTimeAndTarget
        [Fact]
        public async Task PatchRoombaState_Activation_SavesTimeAndTarget()
        {
            _seedRoomba(new Roomba());

            DateTime before = DateTime.UtcNow;
            PatchRoombaStateResponse response = await new RoombaRepository(NewContext()).PatchRoombaState(new PatchRoombaStateRequest
            {
                IsActivation = true,
                Target = RoombaTarget.KITCHEN,
                Phase = RoombaPhase.RUN,
                IsOnline = true,
            });
            DateTime after = DateTime.UtcNow;

            Assert.True(response.IsSuccess);
            Assert.Equal(ResponseCodes.OK, response.ResponseCode);

            ApplicationDbContext context = NewContext();
            Roomba roomba = Assert.Single(context.Roombas);

            AssertDatabaseDate(roomba.LastRoombaActivation, before, after);
            Assert.Equal(roomba.LastRoombaActivation, roomba.LastSeen);
            Assert.Equal("KITCHEN", roomba.LastTarget);
            Assert.Equal("RUN", roomba.Phase);
            Assert.Equal(DateTime.MinValue, roomba.LastRoombaEnd);
        }
        #endregion

        #region PatchRoombaState_NotActivation_KeepsActivationAndTarget
        [Fact]
        public async Task PatchRoombaState_NotActivation_KeepsActivationAndTarget()
        {
            DateTime activation = new DateTime(2026, 11, 30, 10, 0, 0);
            _seedRoomba(new Roomba { LastRoombaActivation = activation, LastTarget = "BEDROOMS" });

            await new RoombaRepository(NewContext()).PatchRoombaState(new PatchRoombaStateRequest
            {
                Target = RoombaTarget.KITCHEN,
                Phase = RoombaPhase.STOP,
            });

            ApplicationDbContext context = NewContext();
            Roomba roomba = Assert.Single(context.Roombas);

            Assert.Equal(activation, roomba.LastRoombaActivation);
            Assert.Equal("BEDROOMS", roomba.LastTarget);
            Assert.Equal("STOP", roomba.Phase);
        }
        #endregion

        #region PatchRoombaState_Finished_SavesEndAndDuration
        [Fact]
        public async Task PatchRoombaState_Finished_SavesEndAndDuration()
        {
            _seedRoomba(new Roomba { LastRoombaActivation = DateTime.UtcNow.AddMinutes(-42).AddSeconds(-5) });

            DateTime before = DateTime.UtcNow;
            await new RoombaRepository(NewContext()).PatchRoombaState(new PatchRoombaStateRequest
            {
                IsFinished = true,
                Phase = RoombaPhase.CHARGE,
            });
            DateTime after = DateTime.UtcNow;

            ApplicationDbContext context = NewContext();
            Roomba roomba = Assert.Single(context.Roombas);

            AssertDatabaseDate(roomba.LastRoombaEnd, before, after);
            Assert.Equal(42, roomba.LastCleanDurationMinutes);
            Assert.Equal("CHARGE", roomba.Phase);
        }
        #endregion

        #region PatchRoombaState_FinishedWithoutActivation_DurationIsZero
        // Sin activacion previa la resta daria dos mil anos de limpieza.
        [Fact]
        public async Task PatchRoombaState_FinishedWithoutActivation_DurationIsZero()
        {
            _seedRoomba(new Roomba { LastCleanDurationMinutes = 30 });

            await new RoombaRepository(NewContext()).PatchRoombaState(new PatchRoombaStateRequest { IsFinished = true });

            ApplicationDbContext context = NewContext();
            Assert.Equal(0, Assert.Single(context.Roombas).LastCleanDurationMinutes);
        }
        #endregion

        #region PatchRoombaState_EmptyBatteryOrMap_KeepPreviousValues
        // Una bateria a 0 o un pmap vacio significan "la roomba no lo dijo", no un
        // valor nuevo.
        [Fact]
        public async Task PatchRoombaState_EmptyBatteryOrMap_KeepPreviousValues()
        {
            _seedRoomba(new Roomba { BatteryPercent = 64, PmapId = "pmap-1", UserPmapvId = "version-1" });

            await new RoombaRepository(NewContext()).PatchRoombaState(new PatchRoombaStateRequest
            {
                BatteryPercent = 0,
                PmapId = string.Empty,
                UserPmapvId = string.Empty,
            });

            ApplicationDbContext context = NewContext();
            Roomba roomba = Assert.Single(context.Roombas);

            Assert.Equal(64, roomba.BatteryPercent);
            Assert.Equal("pmap-1", roomba.PmapId);
            Assert.Equal("version-1", roomba.UserPmapvId);
        }
        #endregion

        #region PatchRoombaState_OverwritesTheRest
        [Fact]
        public async Task PatchRoombaState_OverwritesTheRest()
        {
            _seedRoomba(new Roomba { BatteryPercent = 64, BinFull = true, ErrorCode = 15, ErrorMessage = "error viejo", IsOnline = false });

            DateTime before = DateTime.UtcNow;
            await new RoombaRepository(NewContext()).PatchRoombaState(new PatchRoombaStateRequest
            {
                Phase = RoombaPhase.STUCK,
                BatteryPercent = 12,
                BinFull = false,
                ErrorCode = 0,
                ErrorMessage = string.Empty,
                PmapId = "pmap-2",
                UserPmapvId = "version-2",
                IsOnline = true,
            });
            DateTime after = DateTime.UtcNow;

            ApplicationDbContext context = NewContext();
            Roomba roomba = Assert.Single(context.Roombas);

            Assert.Equal("STUCK", roomba.Phase);
            Assert.Equal(12, roomba.BatteryPercent);
            Assert.False(roomba.BinFull);
            Assert.Equal(0, roomba.ErrorCode);
            Assert.Equal(string.Empty, roomba.ErrorMessage);
            Assert.Equal("pmap-2", roomba.PmapId);
            Assert.Equal("version-2", roomba.UserPmapvId);
            Assert.True(roomba.IsOnline);
            AssertDatabaseDate(roomba.LastSeen, before, after);
        }
        #endregion
    }
}
