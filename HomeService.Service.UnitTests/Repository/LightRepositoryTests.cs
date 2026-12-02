using HomeService.Application.DataTransferObject.Light.GetLightByLocation;
using HomeService.Application.DataTransferObject.Light.PatchLightStatus;
using HomeService.Domain.Model.Entity;
using HomeService.Domain.Model.Enum.Light;
using HomeService.Infraestructure.Persistence.Repository;
using HomeService.Transversal.Wrapper.Base;

namespace HomeService.Service.UnitTests.Repository
{
    public class LightRepositoryTests : RepositoryTestBase
    {
        // Como en el python, las luces se buscan con el tipo de dispositivo "light".
        private const string _lightDeviceType = "light";

        #region _seedLight
        private Light _seedLight(LightLocation lightLocation, string deviceType = _lightDeviceType, bool isOn = false, DateTime? lastStatusChange = null)
        {
            Device device = SeedDevice("salon", $"luz-{lightLocation}", deviceType);

            return Seed(new Light
            {
                DeviceId = device.DeviceId,
                Location = lightLocation.ToString(),
                MqttTopic = $"zigbee2mqtt/{lightLocation}",
                IsOn = isOn,
                Brightness = 200,
                Color = "#FFAA00",
                ColorTemperature = 370,
                LastStatusChange = lastStatusChange ?? DateTime.MinValue,
                IsOnline = true,
                LastSeen = new DateTime(2026, 12, 1, 9, 0, 0),
            });
        }
        #endregion

        #region GetLightByLocation_UnknownLight_NotFound
        [Fact]
        public async Task GetLightByLocation_UnknownLight_NotFound()
        {
            _seedLight(LightLocation.KITCHEN);

            GetLightByLocationResponse response = await new LightRepository(NewContext()).GetLightByLocation(new GetLightByLocationRequest { Location = LightLocation.LIVING_ROOM });

            Assert.False(response.IsSuccess);
            Assert.Equal(ResponseCodes.NOT_FOUND, response.ResponseCode);
            Assert.Equal("light LIVING_ROOM not found", response.Message);
        }
        #endregion

        #region GetLightByLocation_DeviceIsNotALight_NotFound
        [Theory]
        [InlineData("roomba")]
        [InlineData("LIGHT")]
        public async Task GetLightByLocation_DeviceIsNotALight_NotFound(string deviceType)
        {
            _seedLight(LightLocation.KITCHEN, deviceType);

            GetLightByLocationResponse response = await new LightRepository(NewContext()).GetLightByLocation(new GetLightByLocationRequest { Location = LightLocation.KITCHEN });

            Assert.False(response.IsSuccess);
            Assert.Equal(ResponseCodes.NOT_FOUND, response.ResponseCode);
        }
        #endregion

        #region GetLightByLocation_Found_MapsTheDto
        [Fact]
        public async Task GetLightByLocation_Found_MapsTheDto()
        {
            DateTime lastStatusChange = new DateTime(2026, 12, 1, 8, 30, 0);
            _seedLight(LightLocation.KITCHEN, isOn: true, lastStatusChange: lastStatusChange);

            GetLightByLocationResponse response = await new LightRepository(NewContext()).GetLightByLocation(new GetLightByLocationRequest { Location = LightLocation.KITCHEN });

            Assert.True(response.IsSuccess);
            Assert.Equal(ResponseCodes.OK, response.ResponseCode);
            Assert.Equal("luz-KITCHEN", response.LightDto.Name);
            Assert.Equal("salon", response.LightDto.Room);
            Assert.Equal(LightLocation.KITCHEN, response.LightDto.Location);
            Assert.Equal("zigbee2mqtt/KITCHEN", response.LightDto.MqttTopic);
            Assert.True(response.LightDto.IsOn);
            Assert.Equal(200, response.LightDto.Brightness);
            Assert.Equal("#FFAA00", response.LightDto.Color);
            Assert.Equal(370, response.LightDto.ColorTemperature);
            Assert.Equal(lastStatusChange, response.LightDto.LastStatusChange);
            Assert.True(response.LightDto.IsOnline);
            Assert.Equal(new DateTime(2026, 12, 1, 9, 0, 0), response.LightDto.LastSeen);
        }
        #endregion

        #region GetLightByLocation_WithoutZone_RoomIsEmpty
        [Fact]
        public async Task GetLightByLocation_WithoutZone_RoomIsEmpty()
        {
            Device device = Seed(new Device { HouseZoneId = 999, DeviceName = "luz-huerfana", DeviceType = _lightDeviceType });
            Seed(new Light { DeviceId = device.DeviceId, Location = nameof(LightLocation.DIEGO) });

            GetLightByLocationResponse response = await new LightRepository(NewContext()).GetLightByLocation(new GetLightByLocationRequest { Location = LightLocation.DIEGO });

            Assert.True(response.IsSuccess);
            Assert.Equal(string.Empty, response.LightDto.Room);
        }
        #endregion

        #region PatchLightStatus_StatusChanges_SavesItWithTime
        [Fact]
        public async Task PatchLightStatus_StatusChanges_SavesItWithTime()
        {
            _seedLight(LightLocation.KITCHEN, isOn: false);

            DateTime before = DateTime.UtcNow;
            await new LightRepository(NewContext()).PatchLightStatus(new PatchLightStatusRequest { LightLocation = LightLocation.KITCHEN, IsOn = true });
            DateTime after = DateTime.UtcNow;

            Light light = Assert.Single(NewContext().Lights);
            Assert.True(light.IsOn);
            AssertDatabaseDate(light.LastStatusChange, before, after);
        }
        #endregion

        #region PatchLightStatus_SameStatus_DoesNotTouchTheTime
        [Fact]
        public async Task PatchLightStatus_SameStatus_DoesNotTouchTheTime()
        {
            DateTime lastStatusChange = new DateTime(2026, 12, 1, 8, 30, 0);
            _seedLight(LightLocation.KITCHEN, isOn: true, lastStatusChange: lastStatusChange);

            await new LightRepository(NewContext()).PatchLightStatus(new PatchLightStatusRequest { LightLocation = LightLocation.KITCHEN, IsOn = true });

            Light light = Assert.Single(NewContext().Lights);
            Assert.True(light.IsOn);
            Assert.Equal(lastStatusChange, light.LastStatusChange);
        }
        #endregion

        #region PatchLightStatus_UnknownLight_ChangesNothing
        [Fact]
        public async Task PatchLightStatus_UnknownLight_ChangesNothing()
        {
            _seedLight(LightLocation.KITCHEN, isOn: false);

            await new LightRepository(NewContext()).PatchLightStatus(new PatchLightStatusRequest { LightLocation = LightLocation.DIEGO, IsOn = true });

            Light light = Assert.Single(NewContext().Lights);
            Assert.False(light.IsOn);
            Assert.Equal(DateTime.MinValue, light.LastStatusChange);
        }
        #endregion
    }
}
