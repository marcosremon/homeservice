using HomeService.Application.DataTransferObject.Roomba.CreateRoomba;
using HomeService.Application.DataTransferObject.Roomba.PatchRoombaState;
using HomeService.Application.Interface.Application;
using HomeService.Domain.Model.Enum.Roomba;
using HomeService.Transversal.Common.Utils;
using HomeService.Transversal.JsonInterchange.Roomba.CreateRoomba;
using HomeService.Transversal.JsonInterchange.Roomba.PatchRoombaState;
using HomeService.Transversal.Security.Filter;
using Microsoft.AspNetCore.Mvc;

namespace HomeService.Service.WebApi.Controllers
{
    [ApiController]
    [Route("roomba")]
    [ApiKeyAuth]
    public class RoombaController : ControllerBase
    {
        private readonly IRoombaApplication _roombaApplication;

        public RoombaController(IRoombaApplication roombaApplication)
        {
            _roombaApplication = roombaApplication;
        }

        #region CreateRoomba
        [HttpPost("create-roomba")]
        public async Task<IActionResult> CreateRoomba([FromBody] CreateRoombaRequestJson createRoombaRequestJson)
        {
            CreateRoombaResponseJson createRoombaResponseJson = new CreateRoombaResponseJson();

            try
            {
                if (GeneralUtils.IsNullOrEmpty(createRoombaRequestJson.CallOut) ||
                    GeneralUtils.IsNullOrEmpty(createRoombaRequestJson.DeviceName) ||
                    GeneralUtils.IsNullOrEmpty(createRoombaRequestJson.DeviceType))
                {
                    ControllerUtils.SetInvalidDataBaseResponseResult(createRoombaResponseJson);
                }
                else
                {
                    CreateRoombaRequest createRoombaRequest = new CreateRoombaRequest
                    {
                        CallOut = createRoombaRequestJson.CallOut,
                        DeviceName = createRoombaRequestJson.DeviceName,
                        DeviceType = createRoombaRequestJson.DeviceType,
                        Model = createRoombaRequestJson.Model,
                        Manufacturer = createRoombaRequestJson.Manufacturer,
                        MacAddress = createRoombaRequestJson.MacAddress,
                    };

                    CreateRoombaResponse createRoombaResponse = await _roombaApplication.CreateRoomba(createRoombaRequest);
                    ControllerUtils.SetBaseResponseResult(createRoombaResponse, createRoombaResponseJson);
                }
            }
            catch (Exception ex)
            {
                ControllerUtils.SetUnexpectedErrorResponseResult(createRoombaResponseJson, nameof(RoombaController), nameof(CreateRoomba), ex.Message);
            }

            return ControllerUtils.HttpResults(createRoombaResponseJson.ResponseCodeJson, createRoombaResponseJson);
        }
        #endregion

        #region PatchRoombaState
        [HttpPatch("patch-roomba-state")]
        public async Task<IActionResult> PatchRoombaState([FromBody] PatchRoombaStateRequestJson patchRoombaStateRequestJson)
        {
            PatchRoombaStateResponseJson patchRoombaStateResponseJson = new PatchRoombaStateResponseJson();

            try
            {
                RoombaTarget roombaTarget = GeneralUtils.ParseEnum(patchRoombaStateRequestJson.Target, RoombaTarget.FULL_HOUSE);
                RoombaPhase roombaPhase = GeneralUtils.ParseEnum(patchRoombaStateRequestJson.Phase, RoombaPhase.STOP);

                PatchRoombaStateRequest patchRoombaStateRequest = new PatchRoombaStateRequest
                {
                    IsActivation = patchRoombaStateRequestJson.IsActivation,
                    IsFinished = patchRoombaStateRequestJson.IsFinished,
                    Target = roombaTarget,
                    Phase = roombaPhase,
                    BatteryPercent = patchRoombaStateRequestJson.BatteryPercent,
                    BinFull = patchRoombaStateRequestJson.BinFull,
                    ErrorCode = patchRoombaStateRequestJson.ErrorCode,
                    ErrorMessage = patchRoombaStateRequestJson.ErrorMessage,
                    PmapId = patchRoombaStateRequestJson.PmapId,
                    UserPmapvId = patchRoombaStateRequestJson.UserPmapvId,
                    IsOnline = patchRoombaStateRequestJson.IsOnline,
                };

                PatchRoombaStateResponse patchRoombaStateResponse = await _roombaApplication.PatchRoombaState(patchRoombaStateRequest);
                ControllerUtils.SetBaseResponseResult(patchRoombaStateResponse, patchRoombaStateResponseJson);
            }
            catch (Exception ex)
            {
                ControllerUtils.SetUnexpectedErrorResponseResult(patchRoombaStateResponseJson, nameof(RoombaController), nameof(PatchRoombaState), ex.Message);
            }

            return ControllerUtils.HttpResults(patchRoombaStateResponseJson.ResponseCodeJson, patchRoombaStateResponseJson);
        }
        #endregion
    }
}
