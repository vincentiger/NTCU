using Microsoft.Extensions.Configuration;
using NTCUTrainingWeb;
using Xunit;

public class OriginalHlsTests {
 [Fact] public async Task Duration_uses_selected_output_not_a_longer_unselected_audio_track(){
  var root=Path.Combine(Path.GetTempPath(),"ntcu-tracks-"+Guid.NewGuid());Directory.CreateDirectory(root);
  try{
   var c=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{["Media:StorageRoot"]=root}).Build();var s=new MediaStorage(c);var tool=new MediaProcess(c);var j=new MediaJob{LeaseToken=Guid.NewGuid().ToString("N")};var source=s.Source(j.Id);Directory.CreateDirectory(Path.GetDirectoryName(source)!);
   await tool.Run("ffmpeg",new[]{"-v","error","-y","-f","lavfi","-i","color=size=320x240:rate=24:duration=1","-f","lavfi","-t","1","-i","anullsrc=r=48000:cl=stereo","-f","lavfi","-t","3","-i","anullsrc=r=48000:cl=stereo","-map","0:v","-map","1:a","-map","2:a","-c:v","libx264","-threads","2","-c:a","aac","-f","mp4",source},CancellationToken.None);
   Assert.True((await tool.Inspect(source,CancellationToken.None)).Duration>=3);
   var duration=await new HlsTranscoder(s,c).ConvertAsync(j,CancellationToken.None);
   var lines=await File.ReadAllLinesAsync(Path.Combine(s.Output(j.Id,j.LeaseToken),"original.m3u8"));
   var expected=(int)Math.Ceiling(lines.Where(x=>x.StartsWith("#EXTINF:")).Sum(x=>double.Parse(x[8..].TrimEnd(','),System.Globalization.CultureInfo.InvariantCulture)));
   Assert.Equal(expected,duration);Assert.True(duration<3);
   j.LeaseToken=Guid.NewGuid().ToString("N");Assert.Equal(expected,await new HlsTranscoder(s,c).ConvertAsync(j,CancellationToken.None));
  }finally{Directory.Delete(root,true);}
 }
 [Theory]
 [InlineData("libx264",1920,1080,"Packaging")]
 [InlineData("libx264",3840,2160,"Packaging")]
 [InlineData("libvpx-vp9",1920,1080,"Transcoding")]
 public async Task Keeps_resolution_without_low_resolution_outputs_and_reuses_verified_result(string codec,int width,int height,string expectedStage){
  var root=Path.Combine(Path.GetTempPath(),"ntcu-original-"+Guid.NewGuid());Directory.CreateDirectory(root);
  try {
   var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{["Media:StorageRoot"]=root}).Build();
   var storage=new MediaStorage(config);var tool=new MediaProcess(config);var job=new MediaJob{LeaseToken=Guid.NewGuid().ToString("N")};
   var source=storage.Source(job.Id);Directory.CreateDirectory(Path.GetDirectoryName(source)!);
   var args=new List<string>{"-v","error","-y","-f","lavfi","-i",$"testsrc2=size={width}x{height}:rate=24","-t","1","-an","-c:v",codec,"-threads","2","-pix_fmt","yuv420p"};
   args.AddRange(codec=="libx264"?new[]{"-preset","ultrafast"}:new[]{"-deadline","realtime","-cpu-used","8"});args.AddRange(new[]{"-f","mp4",source});
   await tool.Run("ffmpeg",args,CancellationToken.None);
   var stages=new List<string>();await new HlsTranscoder(storage,config).ConvertAsync(job,CancellationToken.None,p=>{stages.Add(p.Stage);return Task.CompletedTask;});
   Assert.Contains(expectedStage,stages);Assert.DoesNotContain("DirectReady",stages);
   var output=storage.Output(job.Id,job.LeaseToken);var playlist=Path.Combine(output,"original.m3u8");
   var info=await tool.Inspect(playlist,CancellationToken.None);Assert.Equal(width,info.Width);Assert.Equal(height,info.Height);Assert.Equal("h264",info.VideoCodec);Assert.Equal(0,info.AudioTracks);
   Assert.DoesNotContain(Directory.GetFiles(output),p=>Path.GetFileName(p).StartsWith("360p")||Path.GetFileName(p).StartsWith("720p"));
   if(codec=="libx264"){
    async Task<string[]> Frames(string path){var text=await tool.Run("ffmpeg",new[]{"-v","error","-i",path,"-map","0:v:0","-f","framemd5","-"},CancellationToken.None);return text.Split('\n').Where(l=>!l.StartsWith('#')&&l.Contains(',')).Select(l=>l.Split(',').Last().Trim()).ToArray();}
    Assert.Equal(await Frames(source),await Frames(playlist));
   }
   job.LeaseToken=Guid.NewGuid().ToString("N");
   var retry=new ConfigurationBuilder().AddConfiguration(config).AddInMemoryCollection(new Dictionary<string,string?>{["Media:FfmpegPath"]="missing-ffmpeg-test"}).Build();
   Assert.Equal(1,await new HlsTranscoder(storage,retry).ConvertAsync(job,CancellationToken.None));
  } finally {Directory.Delete(root,true);}
 }
 [Fact] public async Task Invalid_input_cannot_publish_master(){
  var root=Path.Combine(Path.GetTempPath(),"ntcu-invalid-"+Guid.NewGuid());Directory.CreateDirectory(root);
  try {var c=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{["Media:StorageRoot"]=root}).Build();var s=new MediaStorage(c);var j=new MediaJob{LeaseToken=Guid.NewGuid().ToString("N")};Directory.CreateDirectory(Path.GetDirectoryName(s.Source(j.Id))!);await File.WriteAllTextAsync(s.Source(j.Id),"not a movie");await Assert.ThrowsAsync<InvalidDataException>(()=>new HlsTranscoder(s,c).ConvertAsync(j,CancellationToken.None));Assert.False(File.Exists(Path.Combine(s.Output(j.Id,j.LeaseToken),"master.m3u8")));}finally{Directory.Delete(root,true);}
 }
}
