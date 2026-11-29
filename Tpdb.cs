using System.Drawing;
using System.Net;
partial class Manager {
 static bool IsTpdbAsset(Uri u)=>u.Scheme==Uri.UriSchemeHttps && u.IsDefaultPort && string.IsNullOrEmpty(u.UserInfo) && (u.Host.Equals("theposterdb.com",StringComparison.OrdinalIgnoreCase)||u.Host.EndsWith(".theposterdb.com",StringComparison.OrdinalIgnoreCase));
 async Task<Image> DownloadTpdb(string input){
  if(!Uri.TryCreate(input.Trim(),UriKind.Absolute,out var uri)||!IsTpdbAsset(uri))throw new Exception("Enter an HTTPS TPDb direct image URL, not a search or poster page.");
  using var handler=new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false};using var http=new HttpClient(handler){Timeout=TimeSpan.FromSeconds(40)};
  for(int i=0;i<5;i++){
   using var response=await http.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead);
   if((int)response.StatusCode>=300&&(int)response.StatusCode<400){var location=response.Headers.Location??throw new Exception("Redirect missing destination.");uri=new Uri(uri,location);if(!IsTpdbAsset(uri))throw new Exception("External redirect; download through your browser instead.");continue;}
   if(!response.IsSuccessStatusCode)throw new Exception("Image request returned HTTP "+(int)response.StatusCode+".");
   if(response.Content.Headers.ContentType?.MediaType?.StartsWith("image/",StringComparison.OrdinalIgnoreCase)!=true)throw new Exception("This URL did not return an image.");
   const int limit=25*1024*1024;if(response.Content.Headers.ContentLength>limit)throw new Exception("Image exceeds 25 MB.");
   using var stream=await response.Content.ReadAsStreamAsync();using var ms=new MemoryStream();var buffer=new byte[81920];int n;using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(40));while((n=await stream.ReadAsync(buffer.AsMemory(),timeout.Token))>0){if(ms.Length+n>limit)throw new Exception("Image exceeds 25 MB.");ms.Write(buffer,0,n);}ms.Position=0;using var img=Image.FromStream(ms,true,true);if((long)img.Width*img.Height>40000000)throw new Exception("Image dimensions exceed limit.");return new Bitmap(img);
  }throw new Exception("Too many redirects.");
 }
}
