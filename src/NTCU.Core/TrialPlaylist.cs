using System.Globalization;
namespace NTCUTrainingWeb;
public static class TrialPlaylist {
 public static string[] Limit(string[] lines){
  var output=new List<string>();double elapsed=0;string? pending=null;
  foreach(var line in lines){
   if(line.StartsWith("#EXTINF:")){pending=line;continue;}
   if(line.StartsWith('#')){if(line!="#EXT-X-ENDLIST")output.Add(line);continue;}
   if(string.IsNullOrWhiteSpace(line))continue;
   if(pending==null||!double.TryParse(pending[8..].Split(',')[0],NumberStyles.Float,CultureInfo.InvariantCulture,out var seconds)||seconds<=0)continue;
   if(elapsed+seconds>60)break;
   output.Add(pending);output.Add(line);elapsed+=seconds;pending=null;
  }
  output.Add("#EXT-X-ENDLIST");return output.ToArray();
 }
 public static bool Allows(string[] limited,string file)=>limited.Any(l=>!l.StartsWith('#')&&l==file);
}
