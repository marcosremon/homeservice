using HomeService.Application.DataTransferObject.ChangeComputerStatus.GetComputerStatus;
using HomeService.Application.DataTransferObject.ChangeComputerStatus.TurnOffComputer;
using HomeService.Application.DataTransferObject.ChangeComputerStatus.TurnOnComputer;
using HomeService.Infraestructure.Persistence.Repository;
using HomeService.Transversal.Common.Configuration;
using HomeService.Transversal.Wrapper.Base;

namespace HomeService.Service.UnitTests.Repository
{
    // Solo la configuracion incompleta: con ella completa el repositorio hace ping,
    // Wake on LAN o SSH contra la red de verdad.
    public class ChangeComputerStatusRepositoryTests
    {
        #region _settings
        private static Settings _settings(string mac = "00:00:5E:00:53:01", string broadcastIp = "127.0.0.1", string ip = "127.0.0.1", string user = "unit_tests") => new Settings
        {
            LanComputerMac = mac,
            LanBroadcastIp = broadcastIp,
            LanComputerIp = ip,
            LanCachyosUser = user,
        };
        #endregion

        #region TurnOnComputer_MissingLanSetting_FailsWithoutTouchingTheNetwork
        [Theory]
        [InlineData("", "127.0.0.1", "127.0.0.1")]
        [InlineData("00:00:5E:00:53:01", "", "127.0.0.1")]
        [InlineData("00:00:5E:00:53:01", "127.0.0.1", "")]
        public async Task TurnOnComputer_MissingLanSetting_FailsWithoutTouchingTheNetwork(string mac, string broadcastIp, string ip)
        {
            TurnOnComputerResponse response = await new ChangeComputerStatusRepository(_settings(mac, broadcastIp, ip)).TurnOnComputer();

            Assert.False(response.IsSuccess);
            Assert.Equal(ResponseCodes.UNEXPECTED_ERROR, response.ResponseCode);
            Assert.Contains("LAN_COMPUTER_MAC, LAN_BROADCAST_IP, LAN_COMPUTER_IP", response.Message);
        }
        #endregion

        #region TurnOffComputer_MissingLanSetting_FailsWithoutTouchingTheNetwork
        [Theory]
        [InlineData("", "unit_tests")]
        [InlineData("127.0.0.1", "")]
        public async Task TurnOffComputer_MissingLanSetting_FailsWithoutTouchingTheNetwork(string ip, string user)
        {
            TurnOffComputerResponse response = await new ChangeComputerStatusRepository(_settings(ip: ip, user: user)).TurnOffComputer();

            Assert.False(response.IsSuccess);
            Assert.Equal(ResponseCodes.UNEXPECTED_ERROR, response.ResponseCode);
            Assert.Contains("LAN_COMPUTER_IP, LAN_CACHYOS_USER", response.Message);
        }
        #endregion

        #region GetComputerStatus_MissingIp_FailsAsOff
        [Fact]
        public async Task GetComputerStatus_MissingIp_FailsAsOff()
        {
            GetComputerStatusResponse response = await new ChangeComputerStatusRepository(_settings(ip: string.Empty)).GetComputerStatus();

            Assert.False(response.IsSuccess);
            Assert.False(response.ComputerStatus);
            Assert.Equal(ResponseCodes.UNEXPECTED_ERROR, response.ResponseCode);
            Assert.Contains("LAN_COMPUTER_IP", response.Message);
        }
        #endregion
    }
}
