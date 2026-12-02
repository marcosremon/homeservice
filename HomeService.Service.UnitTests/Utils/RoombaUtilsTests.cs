using System.Text.Json;
using System.Text.Json.Nodes;
using HomeService.Application.DataTransferObject.Roomba.PatchRoombaState;
using HomeService.Domain.Model.Enum.Roomba;
using HomeService.Transversal.Common.Configuration;
using HomeService.Transversal.Common.Roomba;
using HomeService.Transversal.Common.Roomba.Payload;
using HomeService.Transversal.Common.Utils;

namespace HomeService.Service.UnitTests.Utils
{
    // Solo lo que no abre conexion MQTT: el resto habla con la roomba de verdad.
    // ApplyStateMessage, BuildPayload, GetRoombaRoomsIds y ParsePhase son internal
    // para poder probarlos desde aqui (InternalsVisibleTo en Transversal.Common).
    public class RoombaUtilsTests
    {
        #region BuildActivationRequest_Defaults
        [Fact]
        public void BuildActivationRequest_Defaults()
        {
            PatchRoombaStateRequest request = RoombaUtils.BuildActivationRequest(RoombaPhase.CHARGE);

            Assert.Equal(RoombaPhase.CHARGE, request.Phase);
            Assert.Equal(RoombaTarget.FULL_HOUSE, request.Target);
            Assert.False(request.IsActivation);
            Assert.False(request.IsFinished);
            Assert.Equal(0, request.BatteryPercent);
            Assert.False(request.BinFull);
            Assert.Equal(0, request.ErrorCode);
            Assert.Equal(string.Empty, request.ErrorMessage);
            Assert.Equal(string.Empty, request.PmapId);
            Assert.Equal(string.Empty, request.UserPmapvId);
            Assert.True(request.IsOnline);
        }
        #endregion

        #region BuildActivationRequest_CopiesEveryArgument
        [Fact]
        public void BuildActivationRequest_CopiesEveryArgument()
        {
            PatchRoombaStateRequest request = RoombaUtils.BuildActivationRequest(
                RoombaPhase.RUN,
                RoombaTarget.BEDROOMS,
                isActivation: true,
                isFinished: true,
                batteryPercent: 77,
                binFull: true,
                errorCode: 15,
                errorMessage: "El roomba reporto error: codigo 15",
                pmapId: "pmap",
                userPmapvId: "version");

            Assert.Equal(RoombaPhase.RUN, request.Phase);
            Assert.Equal(RoombaTarget.BEDROOMS, request.Target);
            Assert.True(request.IsActivation);
            Assert.True(request.IsFinished);
            Assert.Equal(77, request.BatteryPercent);
            Assert.True(request.BinFull);
            Assert.Equal(15, request.ErrorCode);
            Assert.Equal("El roomba reporto error: codigo 15", request.ErrorMessage);
            Assert.Equal("pmap", request.PmapId);
            Assert.Equal("version", request.UserPmapvId);
            Assert.True(request.IsOnline);
        }
        #endregion

        #region ApplyStateMessage_ReportedState_FillsBatteryBinAndMap
        [Fact]
        public void ApplyStateMessage_ReportedState_FillsBatteryBinAndMap()
        {
            RoombaState roombaState = new RoombaState();

            RoombaUtils.ApplyStateMessage(
                """{"state":{"reported":{"batPct":87,"bin":{"full":true},"pmapId":"pmap-1","userPmapvId":"version-1"}}}""",
                roombaState,
                null);

            Assert.Equal(87, roombaState.Battery);
            Assert.True(roombaState.BinFull);
            Assert.Equal("pmap-1", roombaState.PmapId);
            Assert.Equal("version-1", roombaState.PmapVersion);
            Assert.False(roombaState.PhaseSeen);
            Assert.Empty(roombaState.ActivationEvents);
        }
        #endregion

        #region ApplyStateMessage_FlatState_IsReadToo
        // La roomba manda el estado unas veces dentro de state.reported y otras plano.
        [Fact]
        public void ApplyStateMessage_FlatState_IsReadToo()
        {
            RoombaState roombaState = new RoombaState();

            RoombaUtils.ApplyStateMessage("""{"batPct":42,"cleanMissionStatus":{"phase":"stop"}}""", roombaState, null);

            Assert.Equal(42, roombaState.Battery);
            Assert.True(roombaState.PhaseSeen);
            Assert.Equal(RoombaPhase.STOP, roombaState.Phase);
        }
        #endregion

        #region ApplyStateMessage_WrongTypesOrEmptyMap_AreIgnored
        [Fact]
        public void ApplyStateMessage_WrongTypesOrEmptyMap_AreIgnored()
        {
            RoombaState roombaState = new RoombaState { Battery = 50, PmapId = "pmap-1", PmapVersion = "version-1" };

            RoombaUtils.ApplyStateMessage("""{"batPct":"87","bin":{"full":"yes"},"pmapId":"","userPmapvId":5}""", roombaState, null);

            Assert.Equal(50, roombaState.Battery);
            Assert.False(roombaState.BinFull);
            Assert.Equal("pmap-1", roombaState.PmapId);
            Assert.Equal("version-1", roombaState.PmapVersion);
        }
        #endregion

        #region ApplyStateMessage_InvalidJson_LeavesStateUntouched
        [Theory]
        [InlineData("")]
        [InlineData("no es json")]
        [InlineData("null")]
        [InlineData("[1,2,3]")]
        public void ApplyStateMessage_InvalidJson_LeavesStateUntouched(string rawPayload)
        {
            RoombaState roombaState = new RoombaState { Battery = 50 };

            RoombaUtils.ApplyStateMessage(rawPayload, roombaState, RoombaTarget.KITCHEN, RoombaAction.START);

            Assert.Equal(50, roombaState.Battery);
            Assert.False(roombaState.PhaseSeen);
            Assert.False(roombaState.CommandAccepted);
            Assert.Empty(roombaState.ActivationEvents);
        }
        #endregion

        #region ApplyStateMessage_UnknownPhase_IsNotSeen
        [Theory]
        [InlineData("""{"cleanMissionStatus":{"phase":"evac"}}""")]
        [InlineData("""{"cleanMissionStatus":{"phase":"Run"}}""")]
        [InlineData("""{"cleanMissionStatus":{"phase":1}}""")]
        [InlineData("""{"cleanMissionStatus":{}}""")]
        public void ApplyStateMessage_UnknownPhase_IsNotSeen(string rawPayload)
        {
            RoombaState roombaState = new RoombaState();

            RoombaUtils.ApplyStateMessage(rawPayload, roombaState, RoombaTarget.KITCHEN, RoombaAction.START);

            Assert.False(roombaState.PhaseSeen);
            Assert.Equal(RoombaPhase.STOP, roombaState.Phase);
            Assert.False(roombaState.CommandAccepted);
            Assert.Empty(roombaState.ActivationEvents);
        }
        #endregion

        #region ApplyStateMessage_RunAfterStart_IsOneActivation
        [Fact]
        public void ApplyStateMessage_RunAfterStart_IsOneActivation()
        {
            RoombaState roombaState = new RoombaState();

            RoombaUtils.ApplyStateMessage("""{"batPct":80,"pmapId":"pmap-1","userPmapvId":"version-1"}""", roombaState, RoombaTarget.KITCHEN, RoombaAction.START);
            RoombaUtils.ApplyStateMessage("""{"cleanMissionStatus":{"phase":"run","error":0}}""", roombaState, RoombaTarget.KITCHEN, RoombaAction.START);
            RoombaUtils.ApplyStateMessage("""{"cleanMissionStatus":{"phase":"run","error":0}}""", roombaState, RoombaTarget.KITCHEN, RoombaAction.START);

            Assert.True(roombaState.CommandAccepted);
            Assert.Equal(RoombaPhase.RUN, roombaState.Phase);

            PatchRoombaStateRequest activation = Assert.Single(roombaState.ActivationEvents);
            Assert.True(activation.IsActivation);
            Assert.False(activation.IsFinished);
            Assert.Equal(RoombaPhase.RUN, activation.Phase);
            Assert.Equal(RoombaTarget.KITCHEN, activation.Target);
            Assert.Equal(80, activation.BatteryPercent);
            Assert.Equal("pmap-1", activation.PmapId);
            Assert.Equal("version-1", activation.UserPmapvId);
        }
        #endregion

        #region ApplyStateMessage_RunWithoutStart_IsNotAnActivation
        // Al pausar o mandarla a casa el shadow sigue diciendo "run" un rato: eso no
        // puede pisar LastRoombaActivation.
        [Theory]
        [InlineData(RoombaAction.PAUSE)]
        [InlineData(RoombaAction.DOCK)]
        [InlineData(RoombaAction.RESUME)]
        [InlineData(null)]
        public void ApplyStateMessage_RunWithoutStart_IsNotAnActivation(RoombaAction? roombaAction)
        {
            RoombaState roombaState = new RoombaState();

            RoombaUtils.ApplyStateMessage("""{"cleanMissionStatus":{"phase":"run"}}""", roombaState, null, roombaAction);

            Assert.True(roombaState.PhaseSeen);
            Assert.Equal(RoombaPhase.RUN, roombaState.Phase);
            Assert.False(roombaState.CommandAccepted);
            Assert.Empty(roombaState.ActivationEvents);
        }
        #endregion

        #region ApplyStateMessage_ErrorInSameMessage_GoesIntoTheActivation
        [Fact]
        public void ApplyStateMessage_ErrorInSameMessage_GoesIntoTheActivation()
        {
            RoombaState roombaState = new RoombaState();

            RoombaUtils.ApplyStateMessage("""{"cleanMissionStatus":{"phase":"run","error":15}}""", roombaState, RoombaTarget.KITCHEN, RoombaAction.START);

            PatchRoombaStateRequest activation = Assert.Single(roombaState.ActivationEvents);
            Assert.Equal(15, activation.ErrorCode);
            Assert.Equal("El roomba reporto error: codigo 15", activation.ErrorMessage);
        }
        #endregion

        #region ApplyStateMessage_ErrorZero_ClearsTheMessage
        [Fact]
        public void ApplyStateMessage_ErrorZero_ClearsTheMessage()
        {
            RoombaState roombaState = new RoombaState();

            RoombaUtils.ApplyStateMessage("""{"cleanMissionStatus":{"error":15}}""", roombaState, null);
            Assert.Equal("El roomba reporto error: codigo 15", roombaState.ErrorMessage);

            RoombaUtils.ApplyStateMessage("""{"cleanMissionStatus":{"error":0}}""", roombaState, null);
            Assert.Equal(0, roombaState.ErrorCode);
            Assert.Equal(string.Empty, roombaState.ErrorMessage);
        }
        #endregion

        #region ApplyStateMessage_BackToBase_IsOneFinish
        [Theory]
        [InlineData("charge", RoombaPhase.CHARGE)]
        [InlineData("hmUsrDock", RoombaPhase.HM_USR_DOCK)]
        public void ApplyStateMessage_BackToBase_IsOneFinish(string phase, RoombaPhase expected)
        {
            RoombaState roombaState = new RoombaState();
            string rawPayload = $$$"""{"batPct":95,"cleanMissionStatus":{"phase":"{{{phase}}}"}}""";

            RoombaUtils.ApplyStateMessage(rawPayload, roombaState, RoombaTarget.BEDROOMS, RoombaAction.DOCK);
            RoombaUtils.ApplyStateMessage(rawPayload, roombaState, RoombaTarget.BEDROOMS, RoombaAction.DOCK);

            Assert.True(roombaState.FinishSeen);

            PatchRoombaStateRequest finish = Assert.Single(roombaState.ActivationEvents);
            Assert.True(finish.IsFinished);
            Assert.False(finish.IsActivation);
            Assert.Equal(expected, finish.Phase);
            Assert.Equal(RoombaTarget.BEDROOMS, finish.Target);
            Assert.Equal(95, finish.BatteryPercent);
        }
        #endregion

        #region BuildPayload_StartWithRooms_SendsOrderedRegions
        [Fact]
        public void BuildPayload_StartWithRooms_SendsOrderedRegions()
        {
            long before = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            RoombaPayload roombaPayload = RoombaUtils.BuildPayload(RoombaAction.START, ["4", "11"], "pmap-1", "version-1");
            long after = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            Assert.Equal("start", roombaPayload.Command);
            Assert.Equal("rmtApp", roombaPayload.Initiator);
            Assert.InRange(roombaPayload.Time, before, after);
            Assert.Equal(1, roombaPayload.Ordered);
            Assert.Equal("pmap-1", roombaPayload.PmapId);
            Assert.Equal("version-1", roombaPayload.UserPmapvId);

            Assert.NotNull(roombaPayload.Regions);
            Assert.Equal(new string?[] { "4", "11" }, roombaPayload.Regions.Select(region => region.RegionId));
            Assert.All(roombaPayload.Regions, region =>
            {
                Assert.Equal("rid", region.Type);
                Assert.NotNull(region.Params);
            });
        }
        #endregion

        #region BuildPayload_WithoutRegions_SendsOnlyTheCommand
        // Un START sin habitaciones es la casa entera; el resto de ordenes nunca
        // lleva regiones aunque se las pasen.
        [Theory]
        [InlineData(RoombaAction.START, new string[] { }, "start")]
        [InlineData(RoombaAction.DOCK, new string[] { "11" }, "dock")]
        [InlineData(RoombaAction.PAUSE, new string[] { "11" }, "pause")]
        [InlineData(RoombaAction.RESUME, new string[] { "4", "11" }, "resume")]
        public void BuildPayload_WithoutRegions_SendsOnlyTheCommand(RoombaAction roombaAction, string[] roomIds, string expectedCommand)
        {
            RoombaPayload roombaPayload = RoombaUtils.BuildPayload(roombaAction, [.. roomIds], "pmap-1", "version-1");

            Assert.Equal(expectedCommand, roombaPayload.Command);
            Assert.Equal("rmtApp", roombaPayload.Initiator);
            Assert.Null(roombaPayload.Ordered);
            Assert.Null(roombaPayload.PmapId);
            Assert.Null(roombaPayload.UserPmapvId);
            Assert.Null(roombaPayload.Regions);
        }
        #endregion

        #region BuildPayload_Json_MatchesIRobotProtocol
        // Lo que de verdad le llega a la roomba: nombres en snake_case y sin campos
        // null, que hacen que rechace el comando.
        [Fact]
        public void BuildPayload_Json_MatchesIRobotProtocol()
        {
            RoombaPayload withRegions = RoombaUtils.BuildPayload(RoombaAction.START, ["4", "11"], "pmap-1", "version-1");
            JsonObject regionsJson = JsonNode.Parse(JsonSerializer.Serialize(withRegions, JsonModelConfig.Default))!.AsObject();

            Assert.Equal(new string[] { "command", "time", "initiator", "ordered", "pmap_id", "user_pmapv_id", "regions" }, regionsJson.Select(property => property.Key));
            Assert.Equal(
                """{"region_id":"4","type":"rid","params":{"noAutoPasses":false,"twoPass":false}}""",
                regionsJson["regions"]![0]!.ToJsonString());

            RoombaPayload withoutRegions = RoombaUtils.BuildPayload(RoombaAction.DOCK, [], "pmap-1", "version-1");
            JsonObject plainJson = JsonNode.Parse(JsonSerializer.Serialize(withoutRegions, JsonModelConfig.Default))!.AsObject();

            Assert.Equal(new string[] { "command", "time", "initiator" }, plainJson.Select(property => property.Key));
        }
        #endregion

        #region GetRoombaRoomsIds_FullHouse_IsEmpty
        [Fact]
        public void GetRoombaRoomsIds_FullHouse_IsEmpty()
        {
            Assert.Empty(RoombaUtils.GetRoombaRoomsIds(RoombaTarget.FULL_HOUSE));
        }
        #endregion

        #region GetRoombaRoomsIds_ReadsRegionsFromSettings
        // Los valores salen de TestEnvironment, no del .env real.
        [Theory]
        [InlineData(RoombaTarget.KITCHEN, new string[] { "11" })]
        [InlineData(RoombaTarget.DIEGO, new string[] { "16" })]
        [InlineData(RoombaTarget.MARCOS, new string[] { "21" })]
        [InlineData(RoombaTarget.KITCHEN_AND_GRANDMOTHER, new string[] { "4", "11" })]
        [InlineData(RoombaTarget.BEDROOMS, new string[] { "21", "16" })]
        [InlineData(RoombaTarget.BEDROOM_AND_TOILET, new string[] { "23", "25" })]
        [InlineData(RoombaTarget.HALLWAY_AND_TOILET, new string[] { "19", "22", "24" })]
        [InlineData(RoombaTarget.LIVING_ROOM, new string[] { "1", "18" })]
        public void GetRoombaRoomsIds_ReadsRegionsFromSettings(RoombaTarget roombaTarget, string[] expected)
        {
            Assert.Equal(expected, RoombaUtils.GetRoombaRoomsIds(roombaTarget));
        }
        #endregion

        #region GetRoombaRoomsIds_EveryTargetHasItsSetting
        // Si se anade un destino al enum sin su RoombaTarget_X en Settings, el START
        // fallaria en tiempo de ejecucion: aqui salta antes.
        [Fact]
        public void GetRoombaRoomsIds_EveryTargetHasItsSetting()
        {
            foreach (RoombaTarget roombaTarget in Enum.GetValues<RoombaTarget>().Where(target => target != RoombaTarget.FULL_HOUSE))
                Assert.NotEmpty(RoombaUtils.GetRoombaRoomsIds(roombaTarget));
        }
        #endregion

        #region GetRoombaRoomsIds_MissingSetting_Throws
        // Sin regiones, el START limpiaria la casa entera en vez de la habitacion pedida.
        [Fact]
        public void GetRoombaRoomsIds_MissingSetting_Throws()
        {
            Settings settings = Settings.GetSettings();
            string original = settings.RoombaTargetDiego;

            try
            {
                settings.RoombaTargetDiego = string.Empty;

                InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => RoombaUtils.GetRoombaRoomsIds(RoombaTarget.DIEGO));
                Assert.Contains("RoombaTarget_DIEGO", exception.Message);
            }
            finally
            {
                settings.RoombaTargetDiego = original;
            }
        }
        #endregion

        #region ParsePhase
        [Theory]
        [InlineData("charge", RoombaPhase.CHARGE)]
        [InlineData("run", RoombaPhase.RUN)]
        [InlineData("stop", RoombaPhase.STOP)]
        [InlineData("hmUsrDock", RoombaPhase.HM_USR_DOCK)]
        [InlineData("stuck", RoombaPhase.STUCK)]
        [InlineData("Run", null)]
        [InlineData("hmusrdock", null)]
        [InlineData("evac", null)]
        [InlineData("", null)]
        [InlineData(null, null)]
        public void ParsePhase(string? phase, RoombaPhase? expected)
        {
            Assert.Equal(expected, RoombaUtils.ParsePhase(phase));
        }
        #endregion
    }
}
