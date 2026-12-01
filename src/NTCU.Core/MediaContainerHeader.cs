namespace NTCUTrainingWeb;

// Preliminary container filter only. Worker probe and full decoding remain mandatory.
public static class MediaContainerHeader {
 public static bool IsSupported(ReadOnlySpan<byte> header) {
  if(header.Length>=8 && System.Text.Encoding.ASCII.GetString(header.Slice(4,4)) is "ftyp" or "moov" or "mdat" or "wide")return true;
  if(header.Length>=4 && header[0]==0x1a && header[1]==0x45 && header[2]==0xdf && header[3]==0xa3)return true;
  if(header.Length<188*5)return false;
  for(var i=0;i<5;i++) {
   var packet=header.Slice(i*188,188);
   if(packet[0]!=0x47 || (packet[1]&0x80)!=0 || (packet[3]&0x30)==0)return false;
  }
  return true;
 }
}
