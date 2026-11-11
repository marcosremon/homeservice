using HomeService.Application.DataTransferObject.ChangeComputerStatus.GetComputerStatus;
using HomeService.Application.DataTransferObject.ChangeComputerStatus.TurnOffComputer;
using HomeService.Application.DataTransferObject.ChangeComputerStatus.TurnOnComputer;
using HomeService.Application.Interface.Application;
using HomeService.Transversal.Common.Utils;
using HomeService.Transversal.JsonInterchange.ChangeComputerStatus.GetComputerStatus;
using HomeService.Transversal.JsonInterchange.ChangeComputerStatus.TurnOffComputer;
using HomeService.Transversal.JsonInterchange.ChangeComputerStatus.TurnOnComputer;
using HomeService.Transversal.Security.Filter;
using HomeService.Transversal.Wrapper.Json;
using Microsoft.AspNetCore.Mvc;

namespace HomeService.Service.WebApi.Controllers
{
    [ApiController]
    [Route("change-computer-status")]
    [ApiKeyAuth]
    public class ChangeComputerStatusController : ControllerBase
    {
        private readonly IChangeComputerStatusApplication _changeComputerStatusApplication;

        public ChangeComputerStatusController(IChangeComputerStatusApplication changeComputerStatusApplication)
        {
            _changeComputerStatusApplication = changeComputerStatusApplication;
        }

        #region TurnOnComputer
        [HttpGet("turn-on-computer")]
        public async Task<IActionResult> TurnOnComputer()
        {
            TurnOnComputerResponseJson turnOnComputerResponseJson = new TurnOnComputerResponseJson();

            try
            {
                TurnOnComputerResponse turnOnComputerResponse = await _changeComputerStatusApplication.TurnOnComputer();
                ControllerUtils.SetBaseResponseResult(turnOnComputerResponse, turnOnComputerResponseJson);
            }
            catch (Exception ex)
            {
                ControllerUtils.SetUnexpectedErrorResponseResult(turnOnComputerResponseJson, nameof(ChangeComputerStatusController), nameof(TurnOnComputer), ex.Message);
            }

            return ControllerUtils.HttpResults(turnOnComputerResponseJson.ResponseCodeJson, turnOnComputerResponseJson);
        }
        #endregion

        #region TurnOffComputer
        [HttpGet("turn-off-computer")]
        public async Task<IActionResult> TurnOffComputer()
        {
            TurnOffComputerResponseJson turnOffComputerResponseJson = new TurnOffComputerResponseJson();

            try
            {
                TurnOffComputerResponse turnOffComputerResponse = await _changeComputerStatusApplication.TurnOffComputer();
                ControllerUtils.SetBaseResponseResult(turnOffComputerResponse, turnOffComputerResponseJson);
            }
            catch (Exception ex)
            {
                ControllerUtils.SetUnexpectedErrorResponseResult(turnOffComputerResponseJson, nameof(ChangeComputerStatusController), nameof(TurnOffComputer), ex.Message);
            }

            return ControllerUtils.HttpResults(turnOffComputerResponseJson.ResponseCodeJson, turnOffComputerResponseJson);
        }
        #endregion

        #region GetComputerStatus
        [HttpGet("get-computer-status")]
        public async Task<IActionResult> GetComputerStatus()
        {
            GetComputerStatusResponseJson getComputerStatusResponseJson = new GetComputerStatusResponseJson();

            try
            {
                GetComputerStatusResponse getComputerStatusResponse = await _changeComputerStatusApplication.GetComputerStatus();
                ControllerUtils.SetBaseResponseResult(getComputerStatusResponse, getComputerStatusResponseJson);
                getComputerStatusResponseJson.ComputerStatus = getComputerStatusResponse.ComputerStatus;
            }
            catch (Exception ex)
            {
                ControllerUtils.SetUnexpectedErrorResponseResult(getComputerStatusResponseJson, nameof(ChangeComputerStatusController), nameof(GetComputerStatus), ex.Message);
                getComputerStatusResponseJson.ComputerStatus = false;
            }

            return ControllerUtils.HttpResults(getComputerStatusResponseJson.ResponseCodeJson, getComputerStatusResponseJson);
        }
        #endregion
    }
}
