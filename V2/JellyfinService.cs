using System.Net.Http;
using System.Text.Json.Nodes;
using System.Security.Cryptography;
using System.Text;
using System.IO;
namespace CollectionManager.V2;
internal sealed class JellyfinService : IDisposable {
 readonly HttpClient client;
 internal static string DataDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"JellyfinCollectionManager");
 internal static (string Url,string Key) LoadConnection(){
 var path=Path.Combine(DataDirectory,"connection.json");
 if(!File.Exists(path))return ("http://localhost:8096","");
 var v=System.Text.Json.JsonSerializer.Deserialize<string[]>(File.ReadAllText(path))!;
 return (v[0],Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(v[1]),null,DataProtectionScope.CurrentUser)));
 }
 internal static void SaveConnection(string url,string key){
 Directory.CreateDirectory(DataDirectory);
 var path=Path.Combine(DataDirectory,"connection.json");
 File.WriteAllText(path+".tmp",System.Text.Json.JsonSerializer.Serialize(new[]{url,Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(key),null,DataProtectionScope.CurrentUser))}));
 File.Move(path+".tmp",path,true);
 }
 internal JellyfinService(string url,string key){
 var uri=new Uri(url.TrimEnd('/')+"/");
 if(uri.Scheme!="https" && !(uri.Scheme=="http"&&uri.IsLoopback))throw new ArgumentException("Use HTTPS or localhost HTTP.");
 if(string.IsNullOrWhiteSpace(key))throw new ArgumentException("API key required.");
 client=new HttpClient{BaseAddress=uri,Timeout=TimeSpan.FromMinutes(2)};
 client.DefaultRequestHeaders.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("MediaBrowser","Token=\""+key+"\"");
 }
 internal static string S(JsonNode? n,string k)=>n?[k]?.ToString()??"";
 internal async Task<JsonNode> Get(string path){
 using var r=await client.GetAsync(path);r.EnsureSuccessStatusCode();return JsonNode.Parse(await r.Content.ReadAsStringAsync())!;
 }
 internal async Task<List<JsonNode>> Items(string query,bool recursive=true){
 var rows=new List<JsonNode>();
 while(true){
 var j=await Get("Items?Recursive="+recursive.ToString().ToLowerInvariant()+"&Limit=200&StartIndex="+rows.Count+"&"+query);
 var a=j["Items"]!.AsArray();if(a.Count==0)break;
 rows.AddRange(a.OfType<JsonNode>());
 if(rows.Count>=(j["TotalRecordCount"]?.GetValue<int>()??rows.Count))break;
 }return rows;
 }
 internal Task<List<JsonNode>> Collections()=>Items("IncludeItemTypes=BoxSet");
 internal async Task<List<JsonNode>> Members(string id){
 var q="ParentId="+Uri.EscapeDataString(id)+"&GroupItemsIntoCollections=false";
 var rows=await Items(q,false);
 if(rows.Count==0){foreach(var u in (await Get("Users")).AsArray().OfType<JsonNode>()){
 if(!S(u["Policy"],"IsAdministrator").Equals("true",StringComparison.OrdinalIgnoreCase))continue;
 rows=await Items(q+"&UserId="+Uri.EscapeDataString(S(u,"Id")),false);if(rows.Count>0)break;
 }}return rows;
 }
 static string ImagePath(string id,string type)=>"Items/"+Uri.EscapeDataString(id)+"/Images/"+type+(type=="Backdrop"?"/0":"");
 internal async Task<byte[]?> Image(string id,string type="Primary"){
 using var r=await client.GetAsync(ImagePath(id,type)+"?maxWidth=480&format=png&tag="+Guid.NewGuid().ToString("N"));
 if(r.StatusCode==System.Net.HttpStatusCode.NotFound)return null;
 r.EnsureSuccessStatusCode();return await r.Content.ReadAsByteArrayAsync();
 }
 internal async Task SaveMembership(string id,string name,IEnumerable<string> expected,IEnumerable<string> desired){
 var before=(await Members(id)).Select(x=>S(x,"Id")).ToHashSet(StringComparer.OrdinalIgnoreCase);
 if(before.Count==0||!before.SetEquals(expected))throw new InvalidOperationException("Membership changed or could not be read. Reload before saving.");
 var wanted=desired.ToHashSet(StringComparer.OrdinalIgnoreCase);
 if(wanted.Count==0)throw new InvalidOperationException("Empty collections are blocked.");
 Directory.CreateDirectory(DataDirectory);
 File.WriteAllText(Path.Combine(DataDirectory,"membership-backup-"+Guid.NewGuid()+".json"),System.Text.Json.JsonSerializer.Serialize(new{ServerId=S(await Get("System/Info"),"Id"),Id=id,Name=name,Members=before}));
 foreach(var batch in wanted.Except(before).Chunk(50)){
 using var r=await client.PostAsync("Collections/"+Uri.EscapeDataString(id)+"/Items?Ids="+Uri.EscapeDataString(string.Join(",",batch)),null);r.EnsureSuccessStatusCode();
 }
 foreach(var batch in before.Except(wanted).Chunk(50)){
 using var r=await client.DeleteAsync("Collections/"+Uri.EscapeDataString(id)+"/Items?Ids="+Uri.EscapeDataString(string.Join(",",batch)));r.EnsureSuccessStatusCode();
 }
 for(int i=0;i<4;i++){if(i>0)await Task.Delay(1000);if(wanted.SetEquals((await Members(id)).Select(x=>S(x,"Id"))))return;}
 throw new InvalidOperationException("Membership verification failed. A backup was saved; reload before retrying.");
 }
 internal async Task CreateCollection(string name,string[] ids){
 if(string.IsNullOrWhiteSpace(name)||ids.Length==0)throw new ArgumentException("Name and members required.");
 if((await Collections()).Any(x=>S(x,"Name").Equals(name.Trim(),StringComparison.OrdinalIgnoreCase)))throw new InvalidOperationException("A collection with this name already exists.");
 using var response=await client.PostAsync("Collections?Name="+Uri.EscapeDataString(name.Trim())+"&Ids="+Uri.EscapeDataString(string.Join(",",ids.Take(50))),null);
 response.EnsureSuccessStatusCode();
 var result=JsonNode.Parse(await response.Content.ReadAsStringAsync());var id=S(result,"Id");
 if(string.IsNullOrWhiteSpace(id))throw new InvalidOperationException("Collection creation response did not include an ID. Reload before retrying.");
 foreach(var batch in ids.Skip(50).Chunk(50)){
 using var r=await client.PostAsync("Collections/"+Uri.EscapeDataString(id)+"/Items?Ids="+Uri.EscapeDataString(string.Join(",",batch)),null);r.EnsureSuccessStatusCode();
 }
 for(int i=0;i<4;i++){if(i>0)await Task.Delay(1000);if(ids.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals((await Members(id)).Select(x=>S(x,"Id"))))return;}
 throw new InvalidOperationException("Collection created but membership verification failed. Reload before retrying.");
 }
 internal async Task UploadImage(string id,string type,byte[] bytes,string mime){
 if(type!="Primary"&&type!="Backdrop")throw new ArgumentException("Unsupported artwork type.");
 if(mime!="image/jpeg"&&mime!="image/png")throw new ArgumentException("Unsupported image format.");
 byte[]? previous=null;
 using(var old=await client.GetAsync(ImagePath(id,type))){
 if(old.IsSuccessStatusCode){
 var dir=Path.Combine(DataDirectory,"artwork-backups",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
 previous=await old.Content.ReadAsByteArrayAsync();
 await File.WriteAllBytesAsync(Path.Combine(dir,"original.image"),previous);
 File.WriteAllText(Path.Combine(dir,"metadata.json"),System.Text.Json.JsonSerializer.Serialize(new{ServerId=S(await Get("System/Info"),"Id"),Id=id,Type=type,Mime=old.Content.Headers.ContentType?.MediaType}));
 }else if(old.StatusCode!=System.Net.HttpStatusCode.NotFound)old.EnsureSuccessStatusCode();
 }
 var imageListPath="Items/"+Uri.EscapeDataString(id)+"/Images";
 var before=type=="Backdrop"?(await Get(imageListPath)).AsArray().Where(x=>S(x,"ImageType")=="Backdrop").Select(x=>S(x,"ImageTag")).ToHashSet():new HashSet<string>();
 using var content=new StringContent(Convert.ToBase64String(bytes),Encoding.ASCII,mime);
 using var response=await client.PostAsync(ImagePath(id,type),content);
 response.EnsureSuccessStatusCode();
 if(type=="Backdrop"){
 for(int attempt=0;attempt<5;attempt++){
 if(attempt>0)await Task.Delay(800);
 var rows=(await Get(imageListPath)).AsArray().Where(x=>S(x,"ImageType")=="Backdrop").ToArray();
 var added=rows.Where(x=>!string.IsNullOrEmpty(S(x,"ImageTag"))&&!before.Contains(S(x,"ImageTag"))).ToArray();
 if(added.Length!=1)continue;
 if(!int.TryParse(S(added[0],"ImageIndex"),out int index))throw new InvalidOperationException("New backdrop index unavailable.");
 if(index!=0){
 using var move=await client.PostAsync(imageListPath+"/Backdrop/"+index+"/Index?newIndex=0",null);move.EnsureSuccessStatusCode();
 }
 var verified=(await Get(imageListPath)).AsArray().FirstOrDefault(x=>S(x,"ImageType")=="Backdrop"&&S(x,"ImageIndex")=="0");
 if(S(verified,"ImageTag")==S(added[0],"ImageTag"))return;
 throw new InvalidOperationException("Backdrop uploaded but ordering could not be verified.");
 }
 }
 for(int attempt=0;attempt<5;attempt++){
 if(attempt>0)await Task.Delay(800);
 using var check=await client.GetAsync(ImagePath(id,type)+"?tag="+Guid.NewGuid().ToString("N"));
 if(!check.IsSuccessStatusCode)continue;
 var current=await check.Content.ReadAsByteArrayAsync();
 if(current.SequenceEqual(bytes)||previous==null||!current.SequenceEqual(previous))return;
 }
 throw new InvalidOperationException("Jellyfin accepted the upload but the displayed image did not change. Original artwork was backed up. Refresh before retrying.");
 }
 internal async Task<(int Movies,int Series,int Episodes)> DashboardCounts(IEnumerable<JsonNode> collections,Action<string> progress){
 var ids=new Dictionary<string,HashSet<string>>(StringComparer.OrdinalIgnoreCase){
 ["Movie"]=new(StringComparer.OrdinalIgnoreCase),["Series"]=new(StringComparer.OrdinalIgnoreCase),["Episode"]=new(StringComparer.OrdinalIgnoreCase)};
 void Add(JsonNode item){var type=S(item,"Type");var id=S(item,"Id");if(id.Length>0&&ids.TryGetValue(type,out var set))set.Add(id);}
 async Task Scan(string query){
 int offset=0;var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 while(true){
 var result=await Get("Items?Recursive=true&GroupItemsIntoCollections=false&CollapseBoxSetItems=false&EnableTotalRecordCount=false&SortBy=Id&Limit=200&StartIndex="+offset+"&"+query);
 var page=result["Items"]!.AsArray().OfType<JsonNode>().ToArray();if(page.Length==0)break;
 int fresh=0;foreach(var item in page){if(seen.Add(S(item,"Id")))fresh++;Add(item);}
 if(fresh==0)throw new InvalidOperationException("Jellyfin returned a repeated statistics page.");
 offset+=page.Length;
 }
 }
 var folders=(await Get("Library/VirtualFolders")).AsArray().OfType<JsonNode>().Where(x=>S(x,"ItemId").Length>0).ToArray();
 foreach(var type in ids.Keys){
 progress("Counting individual "+type+" items...");
 await Scan("IncludeItemTypes="+type);
 foreach(var folder in folders)await Scan("IncludeItemTypes="+type+"&ParentId="+Uri.EscapeDataString(S(folder,"ItemId")));
 }
 foreach(var collection in collections){
 progress("Checking collection members: "+S(collection,"Name"));
 foreach(var member in await Members(S(collection,"Id")))Add(member);
 }
 return (ids["Movie"].Count,ids["Series"].Count,ids["Episode"].Count);
 }
 internal async Task<int> CreateBackup(IEnumerable<JsonNode> items,bool artwork,Action<string> progress){
 var sid=S(await Get("System/Info"),"Id");if(string.IsNullOrWhiteSpace(sid))throw new InvalidOperationException("Server identity unavailable.");
 var count=0;
 foreach(var item in items){
 var id=S(item,"Id");var name=S(item,"Name");progress("Backing up "+name);
 var members=(await Members(id)).Select(x=>S(x,"Id")).Where(x=>x.Length>0).Distinct().ToArray();
 if(members.Length==0)throw new InvalidOperationException("Cannot verify membership for "+name+". Earlier completed backups are retained.");
 Directory.CreateDirectory(DataDirectory);
 File.WriteAllText(Path.Combine(DataDirectory,"membership-backup-"+Guid.NewGuid()+".json"),System.Text.Json.JsonSerializer.Serialize(new{ServerId=sid,Id=id,Name=name,Members=members,CreatedUtc=DateTime.UtcNow}));
 if(artwork)foreach(var type in new[]{"Primary","Backdrop"}){
 using var response=await client.GetAsync(ImagePath(id,type));
 if(response.StatusCode==System.Net.HttpStatusCode.NotFound)continue;
 response.EnsureSuccessStatusCode();
 var mime=response.Content.Headers.ContentType?.MediaType;
 if(mime!="image/png"&&mime!="image/jpeg")throw new InvalidOperationException("Unsupported backup image format for "+name);
 var folder=Path.Combine(DataDirectory,"artwork-backups",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(folder);
 await File.WriteAllBytesAsync(Path.Combine(folder,"original.image"),await response.Content.ReadAsByteArrayAsync());
 File.WriteAllText(Path.Combine(folder,"metadata.json"),System.Text.Json.JsonSerializer.Serialize(new{ServerId=sid,Id=id,Name=name,Type=type,Mime=mime,CreatedUtc=DateTime.UtcNow}));
 }
 count++;
 }
 return count;
 }
 public void Dispose()=>client.Dispose();
}
