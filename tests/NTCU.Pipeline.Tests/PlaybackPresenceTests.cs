using NTCUTrainingWeb;using Xunit;
public class PlaybackPresenceTests{
 [Fact]public void Deduplicates_and_ignores_stop_from_superseded_session(){
 var p=new OnlinePresence();var now=DateTime.UtcNow;var old=Guid.NewGuid();var current=Guid.NewGuid();
 p.Playback(7,old,true,now);p.Playback(7,current,true,now);Assert.Equal(1,p.Watching(now));
 p.Playback(7,old,false,now);Assert.Equal(1,p.Watching(now));
 p.Playback(7,current,false,now);Assert.Equal(0,p.Watching(now));
 }
 [Fact]public void Closed_viewers_expire_and_playback_counts_as_online_activity(){
 var p=new OnlinePresence();var now=DateTime.UtcNow;p.Playback(7,Guid.NewGuid(),true,now);
 Assert.Equal(1,p.Touch("browser",7,now));Assert.Equal(1,p.Watching(now.AddSeconds(9)));
 Assert.Equal(0,p.Watching(now.AddSeconds(10)));Assert.Equal(1,p.Touch("browser",7,now.AddSeconds(10)));
 }
}
