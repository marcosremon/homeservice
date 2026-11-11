using HomeService.Application.DataTransferObject.HomeAutomation.Sensor.RainSensor.CreateRainSensor;
using HomeService.Application.DataTransferObject.HomeAutomation.Sensor.RainSensor.PatchRainSensor;
using HomeService.Application.Interface.Application;
using HomeService.Transversal.Common.Utils;
using HomeService.Transversal.JsonInterchange.HomeAutomation.Sensor.RainSensor.CreateRainSensor;
using HomeService.Transversal.JsonInterchange.HomeAutomation.Sensor.RainSensor.PatchRainSensor;
using HomeService.Transversal.Security.Filter;
using Microsoft.AspNetCore.Mvc;

namespace HomeService.Service.WebApi.Controllers
{
    [ApiController]
    [Route("sensors/rain-sensor")]
    [ApiKeyAuth]
    public class RainSensorController : ControllerBase
    {
        private readonly IRainSensorApplication _rainSensorApplication;

        public RainSensorController(IRainSensorApplication rainSensorApplication)
        {
            _rainSensorApplication = rainSensorApplication;
        }

        #region CreateRainSensor
        [HttpPost("create-rain-sensor")]
        public async Task<IActionResult> CreateRainSensor([FromBody] CreateRainSensorRequestJson createRainSensorRequestJson)
        {
            CreateRainSensorResponseJson createRainSensorResponseJson = new CreateRainSensorResponseJson();

            try
            {
                if (string.IsNullOrEmpty(createRainSensorRequestJson.CallOut) ||
                    string.IsNullOrEmpty(createRainSensorRequestJson.DeviceName) ||
                    string.IsNullOrEmpty(createRainSensorRequestJson.DeviceType) ||
                    string.IsNullOrEmpty(createRainSensorRequestJson.Model) ||
                    string.IsNullOrEmpty(createRainSensorRequestJson.Manufacturer))
                {
                    ControllerUtils.SetInvalidDataBaseResponseResult(createRainSensorResponseJson);
                }
                else
                {
                    CreateRainSensorRequest createRainSensorRequest = new CreateRainSensorRequest
                    {
                        CallOut = createRainSensorRequestJson.CallOut,
                        DeviceName = createRainSensorRequestJson.DeviceName,
                        DeviceType = createRainSensorRequestJson.DeviceType,
                        Model = createRainSensorRequestJson.Model,
                        Manufacturer = createRainSensorRequestJson.Manufacturer,
                        MacAddress = createRainSensorRequestJson.MacAddress,
                        AdcValue = createRainSensorRequestJson.AdcValue,
                        WetnessPercent = createRainSensorRequestJson.WetnessPercent,
                        IsRaining = createRainSensorRequestJson.IsRaining,
                    };

                    CreateRainSensorResponse createRainSensorResponse = await _rainSensorApplication.CreateRainSensor(createRainSensorRequest);
                    ControllerUtils.SetBaseResponseResult(createRainSensorResponse, createRainSensorResponseJson);
                }
            }
            catch (Exception ex)
            {
                ControllerUtils.SetUnexpectedErrorResponseResult(createRainSensorResponseJson, nameof(RainSensorController), nameof(CreateRainSensor), ex.Message);
            }

            return ControllerUtils.HttpResults(createRainSensorResponseJson.ResponseCodeJson, createRainSensorResponseJson);
        }
        #endregion

        #region PatchRainSensor
        [HttpPatch("patch-rain-sensor")]
        public async Task<IActionResult> PatchRainSensor([FromBody] PatchRainSensorRequestJson patchRainSensorRequestJson)
        {
            PatchRainSensorResponseJson patchRainSensorResponseJson = new PatchRainSensorResponseJson();

            try
            {
                if (string.IsNullOrEmpty(patchRainSensorRequestJson.CallOut) ||
                    string.IsNullOrEmpty(patchRainSensorRequestJson.DeviceName) ||
                    string.IsNullOrEmpty(patchRainSensorRequestJson.DeviceType))
                {
                    ControllerUtils.SetInvalidDataBaseResponseResult(patchRainSensorResponseJson);
                }
                else
                {
                    PatchRainSensorRequest patchRainSensorRequest = new PatchRainSensorRequest
                    {
                        CallOut = patchRainSensorRequestJson.CallOut,
                        DeviceName = patchRainSensorRequestJson.DeviceName,
                        DeviceType = patchRainSensorRequestJson.DeviceType,
                        Model = patchRainSensorRequestJson.Model,
                        MacAddress = patchRainSensorRequestJson.MacAddress,
                        AdcValue = patchRainSensorRequestJson.AdcValue,
                        WetnessPercent = patchRainSensorRequestJson.WetnessPercent,
                        IsRaining = patchRainSensorRequestJson.IsRaining,
                    };

                    PatchRainSensorResponse patchRainSensorResponse = await _rainSensorApplication.PatchRainSensor(patchRainSensorRequest);
                    ControllerUtils.SetBaseResponseResult(patchRainSensorResponse, patchRainSensorResponseJson);
                    patchRainSensorResponseJson.RainStarted = patchRainSensorResponse.RainStarted;
                }
            }
            catch (Exception ex)
            {
                ControllerUtils.SetUnexpectedErrorResponseResult(patchRainSensorResponseJson, nameof(RainSensorController), nameof(PatchRainSensor), ex.Message);
            }

            return ControllerUtils.HttpResults(patchRainSensorResponseJson.ResponseCodeJson, patchRainSensorResponseJson);
        }
        #endregion
    }
}