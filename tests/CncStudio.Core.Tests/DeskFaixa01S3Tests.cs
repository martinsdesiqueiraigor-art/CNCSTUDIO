using CncStudio.Core.Preferences;

namespace CncStudio.Core.Tests;

/// <summary>DESK-FAIXA-01 S8: arquivo de configurações do Code desktop (exportar e importar).</summary>
public class DeskFaixa01S3Tests
{
    [Fact]
    public void WriteThenReadGivesTheSameSettings()
    {
        var original = new PortableSettings
        {
            Machine = "Lathe", TravelLimitsEnabled = true, LimitMinX = -300, LimitMaxX = 300.5, LimitMinY = null, LimitMaxY = 200,
            LimitMinZ = -150, LimitMaxZ = null, RapidRate = 15000, MaxSpindleSpeed = 3500, FanucIntegersAsThousandths = true,
            Theme = "Light", Cmyk = false, EditorFontSize = 16, ShowCodeHelp = true, LineMotionTint = true, SimSpeed = 20,
        };

        var (read, limits, error) = PortableSettings.Read(original.Write());

        Assert.Null(error);
        Assert.Equal(original, read);
        Assert.Equal(6, limits.Count); // os limites vazios também vão no arquivo (= sem limite)
    }

    [Fact]
    public void MissingFieldsStayNullAndChangeNothing()
    {
        var (read, limits, error) = PortableSettings.Read("""{"formato":"casillas-code-config","versao":1,"RapidRate":12000}""");

        Assert.Null(error);
        Assert.Equal(12000, read!.RapidRate);
        Assert.Null(read.Machine);
        Assert.Null(read.EditorFontSize);
        Assert.Null(read.SimSpeed);
        Assert.Empty(limits);
    }

    [Theory]
    [InlineData("""{"RapidRate":12000}""")]
    [InlineData("""{"formato":"casillas-assist"}""")]
    [InlineData("não é json")]
    [InlineData("""{"formato":"casillas-code-config","versao":99}""")]
    public void OtherFilesAreRefused(string text)
    {
        var (read, _, error) = PortableSettings.Read(text);

        Assert.Null(read);
        Assert.NotNull(error);
    }

    [Fact]
    public void InvalidValuesAreIgnored()
    {
        var (read, _, error) = PortableSettings.Read(
            """{"formato":"casillas-code-config","versao":1,"Machine":"Robo","Theme":"Rosa","RapidRate":-5,"EditorFontSize":200,"SimSpeed":2.5,"Cmyk":"sim"}""");

        Assert.Null(error);
        Assert.Null(read!.Machine);
        Assert.Null(read.Theme);
        Assert.Null(read.RapidRate);
        Assert.Null(read.EditorFontSize);
        Assert.Null(read.SimSpeed);
        Assert.Null(read.Cmyk);
    }
}
