using CDTN.API.Controllers;
using CDTN.BLL.Common;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace CDTN.Tests;

public sealed class TopicPeriodsControllerTests
{
    [Fact]
    public void Gone_ReturnsStandard410Error()
    {
        var controller = new TopicPeriodsController
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext { TraceIdentifier = "topic-period-retired-test" }
            }
        };

        var result = Assert.IsType<ObjectResult>(controller.Gone());
        Assert.Equal(StatusCodes.Status410Gone, result.StatusCode);

        var error = Assert.IsType<ErrorResponse>(result.Value);
        Assert.False(error.Success);
        Assert.Equal("TOPIC_PERIOD_RETIRED", error.Code);
        Assert.Equal("topic-period-retired-test", error.TraceId);
        Assert.NotEmpty(error.Message);
    }
}
