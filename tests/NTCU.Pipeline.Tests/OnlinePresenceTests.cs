using NTCUTrainingWeb;using Xunit;
public class OnlinePresenceTests{
 [Fact]public void Deduplicates_members_expires_and_replaces_visitor_on_login(){var p=new OnlinePresence();var now=DateTime.UtcNow;Assert.Equal(1,p.Touch("browser-a",null,now));Assert.Equal(1,p.Touch("browser-a",7,now));Assert.Equal(1,p.Touch("browser-b",7,now));Assert.Equal(2,p.Touch("browser-c",null,now));Assert.Equal(1,p.Touch("browser-d",null,now.AddMinutes(2)));}
}
