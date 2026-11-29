using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Text.Json.Nodes;
using System.Security.Cryptography;
using System.Text;
namespace CollectionManager.V2;
internal static class ArtworkProviders {
 internal static string Secret(string? value=null,string provider="tmdb"){
 var path=Path.Combine(JellyfinService.DataDirectory,(provider=="openai"?"openai-art.key":"tmdb-art.key"));
 if(value!=null){Directory.CreateDirectory(JellyfinService.DataDirectory);if(value.Length==0){File.Delete(path);return "";}File.WriteAllText(path,Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value),null,DataProtectionScope.CurrentUser)));return value;}
 return File.Exists(path)?Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(File.ReadAllText(path)),null,DataProtectionScope.CurrentUser)):"";
 }
 internal static async Task<byte[]> Download(string url){
 if(!Uri.TryCreate(url,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.IsLoopback)throw new ArgumentException("Enter a public HTTPS image URL.");
 using var http=new HttpClient{Timeout=TimeSpan.FromSeconds(45)};
 using var response=await http.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead);response.EnsureSuccessStatusCode();
 if(response.Content.Headers.ContentType?.MediaType?.StartsWith("image/")!=true)throw new InvalidOperationException("URL did not return an image.");
 using var stream=await response.Content.ReadAsStreamAsync();using var output=new MemoryStream();var buffer=new byte[65536];int n;
 while((n=await stream.ReadAsync(buffer))>0){if(output.Length+n>25*1024*1024)throw new InvalidOperationException("Image exceeds 25 MB.");output.Write(buffer,0,n);}
 return output.ToArray();
 }
 internal static async Task<byte[]> Tmdb(string name,bool wide,string token){
 if(string.IsNullOrWhiteSpace(token))throw new InvalidOperationException("Save a TMDB read token first.");
 using var http=new HttpClient();http.DefaultRequestHeaders.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",token);
 var json=JsonNode.Parse(await http.GetStringAsync("https://api.themoviedb.org/3/search/collection?query="+Uri.EscapeDataString(name)))!;
 string Norm(string s)=>System.Text.RegularExpressions.Regex.Replace(s.ToLowerInvariant().Replace("collection",""),"[^a-z0-9]","");
 var match=(json["results"] as JsonArray)?.FirstOrDefault(x=>Norm(JellyfinService.S(x,"name"))==Norm(name));
 var path=JellyfinService.S(match,wide?"backdrop_path":"poster_path");
 if(!System.Text.RegularExpressions.Regex.IsMatch(path,@"^/[A-Za-z0-9_.-]+$"))throw new InvalidOperationException("No exact TMDB artwork match.");
 return await Download("https://image.tmdb.org/t/p/original"+path);
 }
 internal static async Task<byte[]> Generate(string name,bool wide,string token){
 if(string.IsNullOrWhiteSpace(token))throw new InvalidOperationException("Save an OpenAI API key first.");
 using var http=new HttpClient{Timeout=TimeSpan.FromMinutes(5)};
 http.DefaultRequestHeaders.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",token);
 var prompt="Original cinematic thematic collection artwork for "+name+". "+(wide?"Landscape backdrop, no text.":"Portrait poster, exact collection title.")+" No existing posters, recognizable actors, franchise logos or distinctive character designs.";
 using var content=new StringContent(System.Text.Json.JsonSerializer.Serialize(new{model="gpt-image-1",prompt,size=wide?"1536x1024":"1024x1536",quality="medium",n=1}),Encoding.UTF8,"application/json");
 using var response=await http.PostAsync("https://api.openai.com/v1/images/generations",content);
 if(!response.IsSuccessStatusCode)throw new InvalidOperationException("Image API returned HTTP "+(int)response.StatusCode+". Check billing and model access.");
 var json=JsonNode.Parse(await response.Content.ReadAsStringAsync());
 return Convert.FromBase64String(json?["data"]?[0]?["b64_json"]?.ToString()??throw new InvalidOperationException("No image returned."));
 }
 internal static byte[] Local(string name,bool wide){
 int w=wide?1280:800,h=wide?720:1200;using var bitmap=new Bitmap(w,h);using var g=Graphics.FromImage(bitmap);g.SmoothingMode=SmoothingMode.AntiAlias;
 using var bg=new LinearGradientBrush(new Rectangle(0,0,w,h),Color.FromArgb(12,23,40),Color.FromArgb(43,99,120),45f);g.FillRectangle(bg,0,0,w,h);
 using var pen=new Pen(Color.FromArgb(85,160,190),3);for(int i=0;i<8;i++)g.DrawEllipse(pen,w/2-100-i*55,h/2-100-i*55,200+i*110,200+i*110);
 using var shade=new SolidBrush(Color.FromArgb(210,12,23,40));g.FillRectangle(shade,0,h/3,w,h/3);
 using var font=new Font("Segoe UI",wide?52:46,FontStyle.Bold,GraphicsUnit.Pixel);using var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center};g.DrawString(name,font,Brushes.White,new RectangleF(35,h/3,w-70,h/3),fmt);
 using var ms=new MemoryStream();bitmap.Save(ms,ImageFormat.Png);return ms.ToArray();
 }
}
