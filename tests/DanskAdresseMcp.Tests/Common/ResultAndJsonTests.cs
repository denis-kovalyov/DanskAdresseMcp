using System.Text.Json;
using DanskAdresseMcp.Common;

namespace DanskAdresseMcp.Tests.Common;

public class ResultAndJsonTests
{
    [Fact]
    public void Ok_and_Fail_set_IsOk()
    {
        var ok = Result<int>.Ok(42);
        var fail = Result<int>.Fail(ErrorKind.NotFound, "nope");

        Assert.True(ok.IsOk);
        Assert.Equal(42, ok.Value);
        Assert.False(fail.IsOk);
        Assert.Equal(new Error(ErrorKind.NotFound, "nope"), fail.Error);
    }

    [Fact]
    public void A_default_result_is_not_a_success()
    {
        var result = default(Result<int>);

        Assert.False(result.IsOk);
        Assert.NotNull(result.Error);
    }

    [Fact]
    public void Json_options_use_camelCase_and_keep_danish_letters_readable()
    {
        var json = JsonSerializer.Serialize(new { CityName = "Ærøskøbing, Åbenrå" }, Json.Options);

        Assert.Contains("\"cityName\": \"Ærøskøbing, Åbenrå\"", json);
    }
}
