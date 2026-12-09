using Microsoft.AspNetCore.Mvc;
using MDMS.Application.Common;

namespace MDMS.API.Extensions;

public static class ServiceResultExtensions
{
    // Maps an application result to an HTTP response. Error bodies use the
    // same { message } shape the MVC frontend's client already understands.
    public static IActionResult ToActionResult<T>(
        this ControllerBase controller,
        ServiceResult<T> result)
    {
        return result.Status switch
        {
            ResultStatus.Ok =>
                controller.Ok(result.Value),

            ResultStatus.Created =>
                controller.StatusCode(
                    StatusCodes.Status201Created, result.Value),

            ResultStatus.Accepted =>
                controller.StatusCode(
                    StatusCodes.Status202Accepted, result.Value),

            ResultStatus.Invalid =>
                controller.UnprocessableEntity(
                    new { message = result.Message }),

            ResultStatus.NotFound =>
                controller.NotFound(
                    new { message = result.Message }),

            ResultStatus.Forbidden =>
                controller.StatusCode(
                    StatusCodes.Status403Forbidden,
                    new { message = result.Message }),

            ResultStatus.Conflict =>
                controller.Conflict(
                    new { message = result.Message }),

            _ => controller.StatusCode(
                StatusCodes.Status500InternalServerError)
        };
    }
}
