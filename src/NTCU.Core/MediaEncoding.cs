using Microsoft.Extensions.Configuration;
namespace NTCUTrainingWeb;
// Hardware encoding is opt-in. QSV ICQ and x264 CRF are separate quality scales.
public static class MediaEncoding {
 static bool Qsv(IConfiguration c)=>(c["Media:Processing:Encoder"]??"libx264") switch {"libx264"=>false,"h264_qsv"=>true,_=>throw new InvalidOperationException("Media encoder 必須為 libx264 或 h264_qsv；硬體編碼需先驗證主機支援。")};
 static int Quality(IConfiguration c){var q=c.GetValue("Media:Processing:QsvQuality",20);return q is >=1 and <=51?q:throw new InvalidOperationException("QsvQuality 必須介於 1～51。");}
 static string Preset(IConfiguration c){var p=c["Media:Processing:QsvPreset"]??"fast";return new[]{"veryfast","faster","fast","medium","slow","slower","veryslow"}.Contains(p)?p:throw new InvalidOperationException("QsvPreset 無效。");}
 public static (string Plan,string[] Arguments) Resolve(IConfiguration c){
  var keys=new[]{"Encoder","Crf","Preset","Threads","QsvQuality","QsvPreset"};var snapshot=new ConfigurationBuilder().AddInMemoryCollection(keys.ToDictionary(k=>"Media:Processing:"+k,k=>c["Media:Processing:"+k])).Build();return (Plan(snapshot),Arguments(snapshot));
 }
 public static string Plan(IConfiguration c)=>Qsv(c)?"original-v2-qsv-"+Quality(c)+"-"+Preset(c):"original-v2-"+c.GetValue("Media:Processing:Crf",20)+"-"+(c["Media:Processing:Preset"]??"veryfast");
 public static string[] Arguments(IConfiguration c)=>Qsv(c)
  ?new[]{"-c:v","h264_qsv","-preset",Preset(c),"-global_quality",Quality(c).ToString(),"-look_ahead","0","-async_depth","2","-pix_fmt","nv12","-forced_idr","1","-force_key_frames","expr:gte(t,n_forced*4)"}
  :new[]{"-c:v","libx264","-preset",c["Media:Processing:Preset"]??"veryfast","-threads",c.GetValue("Media:Processing:Threads",2).ToString(),"-crf",c.GetValue("Media:Processing:Crf",20).ToString(),"-pix_fmt","yuv420p","-force_key_frames","expr:gte(t,n_forced*4)"};
}

