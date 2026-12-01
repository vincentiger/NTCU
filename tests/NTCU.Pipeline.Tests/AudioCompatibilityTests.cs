using NTCUTrainingWeb;
using Xunit;
public class AudioCompatibilityTests {
 [Theory]
 [InlineData(1,true)] [InlineData(2,true)] [InlineData(6,false)] [InlineData(0,false)]
 public void Aac_copy_requires_standard_mono_or_stereo(int channels,bool expected){var i=new MediaInspection("h264","yuv420p","aac",1920,1080,10,"mp4","High",40,1,1,"",channels);Assert.Equal(expected,i.AudioCopyCompatible);Assert.True(i.VideoCopyCompatible);}
 [Fact] public void Silent_video_remains_copyable(){var i=new MediaInspection("h264","yuv420p","",1920,1080,10,"mp4","High",40,1,0,"",0);Assert.True(i.CopyCompatible);}
}
