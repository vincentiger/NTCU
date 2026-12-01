using System.Text;
namespace NTCUTrainingWeb;
public static class CourseCsv {
 public static List<string[]> Parse(string csv){
  if(csv.Length>2_000_000)throw new ArgumentException("CSV 限 2 MB。");
  var rows=new List<string[]>();var row=new List<string>();var cell=new StringBuilder();bool quoted=false;
  for(int i=0;i<csv.Length;i++){var c=csv[i];if(c=='"'){if(quoted&&i+1<csv.Length&&csv[i+1]=='"'){cell.Append('"');i++;}else if(quoted)quoted=false;else if(cell.Length==0)quoted=true;else throw new ArgumentException("CSV 引號格式錯誤。");}
   else if(!quoted&&(c==','||c=='\n'||c=='\r')){row.Add(cell.ToString());cell.Clear();if(c!=','){if(c=='\r'&&i+1<csv.Length&&csv[i+1]=='\n')i++;if(row.Any(x=>x.Length>0))rows.Add(row.ToArray());row.Clear();}}
   else cell.Append(c);
  }if(quoted)throw new ArgumentException("CSV 引號未結束。");if(cell.Length>0||row.Count>0){row.Add(cell.ToString());rows.Add(row.ToArray());}if(rows.Count>1001)throw new ArgumentException("每次最多匯入 1000 題。");return rows;
 }
 public static string Write(IEnumerable<IEnumerable<object?>> rows)=>"\uFEFF"+string.Join("\r\n",rows.Select(row=>string.Join(",",row.Select(v=>{var s=v?.ToString()??"";if(s.TrimStart().StartsWith('=')||s.TrimStart().StartsWith('+')||s.TrimStart().StartsWith('-')||s.TrimStart().StartsWith('@'))s="'"+s;return "\""+s.Replace("\"","\"\"")+"\"";}))));
}
