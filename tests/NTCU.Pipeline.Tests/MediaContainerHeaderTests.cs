using NTCUTrainingWeb;
using Xunit;
public class MediaContainerHeaderTests {
 [Fact] public void Transport_stream_requires_five_valid_packet_headers() {
  var bytes=new byte[188*5];
  for(var i=0;i<5;i++){bytes[i*188]=0x47;bytes[i*188+3]=0x10;}
  Assert.True(MediaContainerHeader.IsSupported(bytes));
  Assert.False(MediaContainerHeader.IsSupported(bytes.AsSpan(0,188*4)));
  bytes[188*3]=0;Assert.False(MediaContainerHeader.IsSupported(bytes));
 }
 [Fact] public void Random_or_text_data_is_rejected() {
  Assert.False(MediaContainerHeader.IsSupported(new byte[1024]));
  Assert.False(MediaContainerHeader.IsSupported("<html>not a video</html>"u8));
 }
}
