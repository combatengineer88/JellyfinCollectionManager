using System.Text.Json.Nodes;
namespace CollectionManager.V2;
internal static class CollectionAnalysis {
 internal record Suggestion(string Name,string Category,string[] Members);
 internal record Overlap(string First,string Second,int Shared,int FirstCount,int SecondCount,double Similarity);
 static string S(JsonNode? n,string k)=>JellyfinService.S(n,k);
 static IEnumerable<string> Values(JsonNode? node){
 if(node is JsonArray a)foreach(var v in a){var name=v is JsonObject?S(v,"Name"):v?.ToString()??"";if(!string.IsNullOrWhiteSpace(name))yield return name;}
 }
 internal static List<Suggestion> Suggest(IEnumerable<JsonNode> media,int minimum=3){
 var groups=new Dictionary<(string Category,string Name),HashSet<string>>();
 void Add(string category,string name,string id){
 if(string.IsNullOrWhiteSpace(name)||string.IsNullOrWhiteSpace(id))return;
 var key=(category,name.Trim());if(!groups.TryGetValue(key,out var ids))groups[key]=ids=new(StringComparer.OrdinalIgnoreCase);ids.Add(id);
 }
 var all=media.ToArray();
 foreach(var item in all){
 var id=S(item,"Id");
 if(S(item,"Type")=="Movie"){
 var title=S(item,"Name");var match=System.Text.RegularExpressions.Regex.Match(title,@"^(.+?)(?::\s+|\s+[-–]\s+|\s+(?:Part\s+)?(?:[2-9]|II|III|IV|VI|VII|VIII|IX|X)\b)",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
 if(match.Success&&match.Groups[1].Value.Trim().Length>=4)Add("Franchise candidate",match.Groups[1].Value.Trim()+" Collection",id);
 foreach(var tag in Values(item["Tags"]))if(tag.EndsWith(" Collection",StringComparison.OrdinalIgnoreCase)||tag.EndsWith(" Franchise",StringComparison.OrdinalIgnoreCase))Add("Franchise candidate",tag,id);
 }
 foreach(var genre in Values(item["Genres"]))Add("Genre",genre,id);
 foreach(var studio in Values(item["Studios"]))Add("Studio",studio,id);
 foreach(var tag in Values(item["Tags"]))Add("Tag",tag,id);
 foreach(var person in (item["People"] as JsonArray??new JsonArray()).OfType<JsonNode>()){
 var type=S(person,"Type");if(type=="Actor"||type=="Director")Add(type,S(person,"Name"),id);
 }
 if(int.TryParse(S(item,"ProductionYear"),out int year)&&year>=1880&&year<=2100)Add("Decade",(year/10*10)+"s",id);
 }
 foreach(var group in groups.Where(x=>x.Key.Category=="Franchise candidate").ToArray()){
 var prefix=System.Text.RegularExpressions.Regex.Replace(group.Key.Name,@"\s+(Collection|Franchise)$","",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
 foreach(var movie in all.Where(x=>S(x,"Type")=="Movie")){
 var title=S(movie,"Name").Trim();
 if(title.Equals(prefix,StringComparison.OrdinalIgnoreCase))group.Value.Add(S(movie,"Id"));
 }
 }
 return groups.Where(x=>x.Value.Count>=(x.Key.Category=="Franchise candidate"?2:minimum)).Select(x=>new Suggestion(x.Key.Name,x.Key.Category,x.Value.OrderBy(v=>v).ToArray())).OrderBy(x=>x.Category).ThenBy(x=>x.Name).ToList();
 }
 internal static List<Overlap> Duplicates(IEnumerable<(string Name,string[] Members)> source,double threshold=.65){
 var rows=source.Select(x=>(x.Name,Ids:x.Members.ToHashSet(StringComparer.OrdinalIgnoreCase))).ToArray();
 var result=new List<Overlap>();
 for(int i=0;i<rows.Length;i++)for(int j=i+1;j<rows.Length;j++){
 var a=rows[i];var b=rows[j];int shared=a.Ids.Count(b.Ids.Contains);int union=a.Ids.Count+b.Ids.Count-shared;
 double score=union==0?0:(double)shared/union;
 if(score>=threshold||a.Name.Trim().Equals(b.Name.Trim(),StringComparison.OrdinalIgnoreCase))result.Add(new(a.Name,b.Name,shared,a.Ids.Count,b.Ids.Count,score));
 }
 return result.OrderByDescending(x=>x.Similarity).ToList();
 }
}
