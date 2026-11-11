using HomeService.Application.DataTransferObject.HomeAutomation.Sensor.PresenceSensor.CreatePresenceSensor;
using HomeService.Application.DataTransferObject.HomeAutomation.Sensor.PresenceSensor.PatchPresenceSensorData;
using HomeService.Application.Interface.Application;
using HomeService.Transversal.Common.Utils;
using HomeService.Transversal.JsonInterchange.HomeAutomation.Sensor.PresenceSensor.CreatePresenceSensor;
using HomeService.Transversal.JsonInterchange.HomeAutomation.Sensor.PresenceSensor.PatchPresenceSensorData;
using HomeService.Transversal.Security.Filter;
using Microsoft.AspNetCore.Mvc;

namespace HomeService.Service.WebApi.Controllers
{
    // "sensor" en singular, a diferencia de rain y temperature: es la ruta que ya
    // usan los dispositivos, asi que no se toca.
    [ApiController]
    [Route("sensor/presence-sensor")]
    [ApiKeyAuth]
    public class PresenceSensorController : ControllerBase
    {
        private readonly IPresenceSensorApplication _presenceSensorApplication;

        public PresenceSensorController(IPresenceSensorApplication presenceSensorApplication)
        {
            _presenceSensorApplication = presenceSensorApplication;
        }

        #region CreatePresenceSensor
        [HttpPost("create-presence-sensor")]
        public async Task<IActionResult> CreatePresenceSensor([FromBody] CreatePresenceSensorRequestJson createPresenceSensorRequestJson)
        {
            CreatePresenceSensorResponseJson createPresenceSensorResponseJson = new CreatePresenceSensorResponseJson();

            try
            {
                if (GeneralUtils.IsNullOrEmpty(createPresenceSensorRequestJson.CallOut) ||
                    GeneralUtils.IsNullOrEmpty(createPresenceSensorRequestJson.DeviceName) ||
                    GeneralUtils.IsNullOrEmpty(createPresenceSensorRequestJson.DeviceType))
                {
                    ControllerUtils.SetInvalidDataBaseResponseResult(createPresenceSensorResponseJson);
                }
                else
                {
                    CreatePresenceSensorRequest createPresenceSensorRequest = new CreatePresenceSensorRequest
                    {
                        CallOut = createPresenceSensorRequestJson.CallOut,
                        DeviceName = createPresenceSensorRequestJson.DeviceName,
                        DeviceType = createPresenceSensorRequestJson.DeviceType,
                        Ts = createPresenceSensorRequestJson.Ts,
                        Presence = createPresenceSensorRequestJson.Presence,
                        DistanceCm = createPresenceSensorRequestJson.DistanceCm,
                        Motion = createPresenceSensorRequestJson.Motion,
                        Model = createPresenceSensorRequestJson.Model,
                        Manufacturer = createPresenceSensorRequestJson.Manufacturer,
                        MacAddress = createPresenceSensorRequestJson.MacAddress,
                    };

                    CreatePresenceSensorResponse createPresenceSensorResponse = await _presenceSensorApplication.CreatePresenceSensor(createPresenceSensorRequest);
                    ControllerUtils.SetBaseResponseResult(createPresenceSensorResponse, createPresenceSensorResponseJson);
                }
            }
            catch (Exception ex)
            {
                ControllerUtils.SetUnexpectedErrorResponseResult(createPresenceSensorResponseJson, nameof(PresenceSensorController), nameof(CreatePresenceSensor), ex.Message);
            }

            return ControllerUtils.HttpResults(createPresenceSensorResponseJson.ResponseCodeJson, createPresenceSensorResponseJson);
        }
        #endregion

        #region PatchPresenceSensorData
        [HttpPatch("patch-presence-sensor-data")]
        public async Task<IActionResult> PatchPresenceSensorData([FromBody] PatchPresenceSensorDataRequestJson patchPresenceSensorDataRequestJson)
        {
            PatchPresenceSensorDataResponseJson patchPresenceSensorDataResponseJson = new PatchPresenceSensorDataResponseJson();

            try
            {
                if (GeneralUtils.IsNullOrEmpty(patchPresenceSensorDataRequestJson.CallOut) ||
                    GeneralUtils.IsNullOrEmpty(patchPresenceSensorDataRequestJson.DeviceName) ||
                    GeneralUtils.IsNullOrEmpty(patchPresenceSensorDataRequestJson.DeviceType))
                {
                    ControllerUtils.SetInvalidDataBaseResponseResult(patchPresenceSensorDataResponseJson);
                }
                else
                {
                    PatchPresenceSensorDataRequest patchPresenceSensorDataRequest = new PatchPresenceSensorDataRequest
                    {
                        CallOut = patchPresenceSensorDataRequestJson.CallOut,
                        DeviceName = patchPresenceSensorDataRequestJson.DeviceName,
                        DeviceType = patchPresenceSensorDataRequestJson.DeviceType,
                        Model = patchPresenceSensorDataRequestJson.Model,
                        Manufacturer = patchPresenceSensorDataRequestJson.Manufacturer,
                        MacAddress = patchPresenceSensorDataRequestJson.MacAddress,
                        Ts = patchPresenceSensorDataRequestJson.Ts,
                        Presence = patchPresenceSensorDataRequestJson.Presence,
                        DistanceCm = patchPresenceSensorDataRequestJson.DistanceCm,
                        Motion = patchPresenceSensorDataRequestJson.Motion,
                    };

                    PatchPresenceSensorDataResponse patchPresenceSensorDataResponse = await _presenceSensorApplication.PatchPresenceSensorData(patchPresenceSensorDataRequest);
                    ControllerUtils.SetBaseResponseResult(patchPresenceSensorDataResponse, patchPresenceSensorDataResponseJson);
                }
            }
            catch (Exception ex)
            {
                ControllerUtils.SetUnexpectedErrorResponseResult(patchPresenceSensorDataResponseJson, nameof(PresenceSensorController), nameof(PatchPresenceSensorData), ex.Message);
            }

            return ControllerUtils.HttpResults(patchPresenceSensorDataResponseJson.ResponseCodeJson, patchPresenceSensorDataResponseJson);
        }
        #endregion
    }
}
