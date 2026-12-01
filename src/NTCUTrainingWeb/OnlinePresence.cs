namespace NTCUTrainingWeb;
public sealed class OnlinePresence {
 readonly Dictionary<string,DateTime> visitors=new();
 readonly Dictionary<int,(Guid Session,DateTime Seen)> viewers=new();
 readonly object gate=new();
 public int Touch(string visitor,int? member,DateTime now){lock(gate){Prune(now);var keyName=member.HasValue?"m:"+member.Value:"v:"+visitor;if(member.HasValue)visitors.Remove("v:"+visitor);if(visitors.Count<10000||visitors.ContainsKey(keyName))visitors[keyName]=now;return visitors.Count;}}
 public void Playback(int member,Guid session,bool playing,DateTime now){lock(gate){
  Prune(now);
  if(playing){viewers[member]=(session,now);visitors["m:"+member]=now;}
  else if(viewers.TryGetValue(member,out var current)&&current.Session==session)viewers.Remove(member);
 }}
 public int Watching(DateTime now){lock(gate){Prune(now);return viewers.Count;}}
 void Prune(DateTime now){
  foreach(var key in visitors.Where(x=>now-x.Value>=TimeSpan.FromMinutes(2)).Select(x=>x.Key).ToArray())visitors.Remove(key);
  foreach(var key in viewers.Where(x=>now-x.Value.Seen>=TimeSpan.FromSeconds(10)).Select(x=>x.Key).ToArray())viewers.Remove(key);
 }
}
