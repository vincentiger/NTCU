using NTCUTrainingWeb;
using Xunit;
public class TrialPlaylistTests{
 [Fact]public void Excludes_segments_after_first_minute_and_closes_playlist(){
 var lines=new List<string>{"#EXTM3U","#EXT-X-TARGETDURATION:6","#EXT-X-MEDIA-SEQUENCE:0"};
 for(var i=0;i<20;i++){lines.Add("#EXTINF:6,");lines.Add($"original_{i:00000}.ts");}
 var output=TrialPlaylist.Limit(lines.ToArray());
 Assert.Equal(10,output.Count(x=>x.EndsWith(".ts")));Assert.Equal("#EXT-X-ENDLIST",output[^1]);
 Assert.True(TrialPlaylist.Allows(output,"original_00009.ts"));Assert.False(TrialPlaylist.Allows(output,"original_00010.ts"));
 }
 [Fact]public void Does_not_expose_segment_crossing_limit_or_unknown_duration(){
 var result=TrialPlaylist.Limit(["#EXTM3U","#EXTINF:59.5,","first.ts","#EXTINF:5.0,","second.ts"]);
 Assert.True(TrialPlaylist.Allows(result,"first.ts"));Assert.False(TrialPlaylist.Allows(result,"second.ts"));
 Assert.False(TrialPlaylist.Allows(TrialPlaylist.Limit(["#EXTM3U","unbounded.ts"]),"unbounded.ts"));
 }
}
