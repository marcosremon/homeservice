using HomeService.Application.DataTransferObject.Alexa;
using HomeService.Application.Interface.Application;
using HomeService.Application.Interface.Security;
using HomeService.Transversal.Common.Configuration;
using HomeService.Transversal.Common.Utils;
using HomeService.Transversal.JsonInterchange.Alexa;
using HomeService.Transversal.Security.Filter;
using HomeService.Transversal.Wrapper.Json;
using Microsoft.AspNetCore.Mvc;

namespace HomeService.Service.WebApi.Controllers
{
    // Sin [ApiKeyAuth]: quien llama es Amazon, que no conoce la X-Api-Key. Tampoco
    // [AlexaAuth]: la firma se verifica dentro de la accion porque el bypass de
    // pruebas tiene que saltarse a la vez la firma y la comprobacion del skill id.
    [ApiController]
    [Route("alexa")]
    public class AlexaController : ControllerBase
    {
        private readonly IAlexaApplication _alexaApplication;
        private readonly IAlexaRequestVerifier _alexaRequestVerifier;
        private readonly Settings _settings;

        public AlexaController(IAlexaApplication alexaApplication, IAlexaRequestVerifier alexaRequestVerifier, Settings settings)
        {
            _alexaApplication = alexaApplication;
            _alexaRequestVerifier = alexaRequestVerifier;
            _settings = settings;
        }

        #region SendAlexaOrder
        // El cuerpo no se enlaza como parametro: el verificador tiene que leerlo en
        // crudo antes, y despues AlexaUtils lo vuelve a leer del buffer.
        [HttpPost]
        public async Task<IActionResult> SendAlexaOrder([FromHeader(Name = DebugBypass.HeaderName)] string? xDebugKey)
        {
            AlexaResponseJson alexaResponseJson = new AlexaResponseJson();

            try
            {
                // Bypass de pruebas (X-Debug-Key): omite firma de Amazon y validacion de skill.
                bool bypass = DebugBypass.IsRequested(xDebugKey);

                if (!bypass && !await _alexaRequestVerifier.AmazonApprove(Request))
                {
                    ControllerUtils.SetAlexaResponseResult(alexaResponseJson, ResponseCodesJson.UNAUTHORIZED, false, "Llamada realizada por un dispositivo no autorizado");
                }
                else
                {
                    AlexaRequestJson? alexaRequestJson = await AlexaUtils.ReadAlexaRequestJson(Request);

                    if (alexaRequestJson?.AlexaRequestData is null)
                    {
                        ControllerUtils.SetAlexaResponseResult(alexaResponseJson, ResponseCodesJson.BAD_REQUEST, false, "AlexaController -> SendAlexaOrder -> AlexaRequestData nula o ausente");
                    }
                    else if (!bypass && !AlexaUtils.CheckSkillOrigin(alexaRequestJson.Session, _settings.AlexaSkillId))
                    {
                        ControllerUtils.SetAlexaResponseResult(alexaResponseJson, ResponseCodesJson.UNAUTHORIZED, false, "Peticion de una skill no autorizada");
                    }
                    else
                    {
                        AlexaRequest alexaRequest = new AlexaRequest
                        {
                            Version = alexaRequestJson.Version,
                            Session = alexaRequestJson.Session,
                            AlexaRequestData = alexaRequestJson.AlexaRequestData,
                            Context = alexaRequestJson.Context,
                        };

                        AlexaResponse alexaResponse = await _alexaApplication.SendAlexaOrder(alexaRequest);

                        alexaResponseJson.Version = alexaResponse.Version;
                        alexaResponseJson.SessionAttributes = alexaResponse.SessionAttributes;
                        alexaResponseJson.AlexaResponseContent = alexaResponse.AlexaResponseContent;

                        ControllerUtils.SetAlexaResponseResult(alexaResponseJson, ResponseCodesJson.OK, true, "All success");
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"AlexaController -> SendAlexaOrder -> Error inesperado {ex}");
                ControllerUtils.SetAlexaResponseResult(alexaResponseJson, ResponseCodesJson.UNEXPECTED_ERROR, false, "Error inesperado al procesar la peticion");
            }

            return ControllerUtils.HttpResults(alexaResponseJson.BaseResponseJson.ResponseCodeJson, alexaResponseJson);
        }
        #endregion
    }
}
