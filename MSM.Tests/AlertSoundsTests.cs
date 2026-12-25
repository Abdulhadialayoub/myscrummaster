using System.Text;
using MSM.TRAY.Concrete;
using Xunit;

namespace MSM.Tests;

public class AlertSoundsTests
{
    [Fact]
    public void CreateWav_GivesEveryAlertItsOwnValidSound()
    {
        var files = Enum.GetValues<AlertSound>().Select(AlertSounds.CreateWav).ToList();

        Assert.All(files, wav =>
        {
            Assert.Equal("RIFF", Encoding.ASCII.GetString(wav, 0, 4));
            Assert.Equal(wav.Length - 8, BitConverter.ToInt32(wav, 4));
            Assert.Equal(wav.Length - 44, BitConverter.ToInt32(wav, 40));
            Assert.Contains(wav.Skip(44), b => b != 0);
        });
        Assert.Equal(files.Count, files.Select(Convert.ToBase64String).Distinct().Count());
    }
}
