using HomeService.Transversal.Common.Configuration;
using HomeService.Transversal.JsonInterchange.Alexa;
using HomeService.Transversal.Wrapper.Base;
using HomeService.Transversal.Wrapper.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace HomeService.Transversal.Common.Utils;

public static class ControllerUtils
{
    #region HttpResults
    public static IActionResult HttpResults(ResponseCodesJson responseCodesJson, object? content = null) => responseCodesJson switch
    {
        ResponseCodesJson.OK => _json(StatusCodes.Status200OK, content),
        ResponseCodesJson.CREATED => _json(StatusCodes.Status201Created, content),
        ResponseCodesJson.ACCEPTED => _json(StatusCodes.Status202Accepted, content),
        ResponseCodesJson.NO_CONTENT => new StatusCodeResult(StatusCodes.Status204NoContent),
        ResponseCodesJson.BAD_REQUEST => _json(StatusCodes.Status400BadRequest, content),
        ResponseCodesJson.UNAUTHORIZED => _json(StatusCodes.Status401Unauthorized, content),
        ResponseCodesJson.FORBIDDEN => _json(StatusCodes.Status403Forbidden, content),
        ResponseCodesJson.NOT_FOUND => _json(StatusCodes.Status404NotFound, content),
        ResponseCodesJson.METHOD_NOT_ALLOWED => _json(StatusCodes.Status405MethodNotAllowed, content),
        ResponseCodesJson.CONFLICT => _json(StatusCodes.Status409Conflict, content),
        ResponseCodesJson.UNSUPPORTED_MEDIA_TYPE => _json(StatusCodes.Status415UnsupportedMediaType, content),
        ResponseCodesJson.INTERNAL_SERVER_ERROR => _json(StatusCodes.Status500InternalServerError, content),
        ResponseCodesJson.GATEWAY_TIMEOUT => _json(StatusCodes.Status504GatewayTimeout, content),

        ResponseCodesJson.ANY_ROOMBA_EXIST => _json(StatusCodes.Status409Conflict, content),
        ResponseCodesJson.ERROR_READING_FILE => _json(StatusCodes.Status500InternalServerError, content),
        ResponseCodesJson.MOVEMENT_NOT_FOUND => _json(StatusCodes.Status404NotFound, content),
        ResponseCodesJson.ERROR_EMAIL => _json(StatusCodes.Status400BadRequest, content),
        ResponseCodesJson.UNEXPECTED_ERROR => _json(StatusCodes.Status500InternalServerError, content),
        ResponseCodesJson.INVALID_DATA => _json(StatusCodes.Status400BadRequest, content),
        ResponseCodesJson.TOKEN_NO_VALID => _json(StatusCodes.Status401Unauthorized, content),

        _ => _json(StatusCodes.Status500InternalServerError, content)
    };
    #endregion

    #region ResponseResults

    #region SetBaseResponseResult
    public static void SetBaseResponseResult(BaseResponse baseResponse, BaseResponseJson baseResponseJson)
    {
        baseResponseJson.IsSuccess = baseResponse.IsSuccess;
        baseResponseJson.Message = baseResponse.Message;
        baseResponseJson.ResponseCodeJson = (ResponseCodesJson)baseResponse.ResponseCode;
    }
    #endregion

    #region SetInvalidDataBaseResponseResult
    public static void SetInvalidDataBaseResponseResult(BaseResponseJson baseResponseJson)
    {
        baseResponseJson.IsSuccess = false;
        baseResponseJson.Message = "The data is invalid check the request";
        baseResponseJson.ResponseCodeJson = ResponseCodesJson.INVALID_DATA;
    }
    #endregion

    #region SetUnexpectedErrorResponseResult
    public static void SetUnexpectedErrorResponseResult(BaseResponseJson baseResponseJson, string controller, string endpoint, string ex)
    {
        baseResponseJson.ResponseCodeJson = ResponseCodesJson.UNEXPECTED_ERROR;
        baseResponseJson.IsSuccess = false;
        baseResponseJson.Message = $"Unexpected error on -> {controller} -> {endpoint}: {ex}";
    }
    #endregion

    #region AlexaResponseResults

    #region SetAlexaErrorResponseResult
    public static void SetAlexaErrorResponseResult(AlexaResponseJson alexaResponseJson, ResponseCodesJson responseCodesJson, string message)
    {
        alexaResponseJson.BaseResponseJson.ResponseCodeJson = responseCodesJson;
        alexaResponseJson.BaseResponseJson.IsSuccess = false;
        alexaResponseJson.BaseResponseJson.Message = message;
    }
    #endregion

    #region SetAlexaSuccessResponseResult
    public static void SetAlexaSuccessResponseResult(AlexaResponseJson alexaResponseJson, string message)
    {
        alexaResponseJson.BaseResponseJson.ResponseCodeJson = ResponseCodesJson.OK;
        alexaResponseJson.BaseResponseJson.IsSuccess = true;
        alexaResponseJson.BaseResponseJson.Message = message;
    }
    #endregion

    #endregion

    #endregion

    #region _json
    private static IActionResult _json(int statusCode, object? content) => new JsonResult(content, JsonModelConfig.Default) { StatusCode = statusCode };
    #endregion
}