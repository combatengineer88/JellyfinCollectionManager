using System.IO;
using System.Text.Json.Nodes;
using System.Windows.Media.Imaging;
using W = System.Windows;
using C = System.Windows.Controls;
using M = System.Windows.Media;
namespace CollectionManager.V2;
internal sealed class CollectionWindow : W.Window {
 readonly C.DockPanel root=new();
 readonly C.StackPanel sidebar=new();
 readonly C.StackPanel body=new();
 readonly C.TextBlock status=new(){Text="Disconnected",Margin=new W.Thickness(12)};
 readonly C.TextBox search=new(){Margin=new W.Thickness(0,8,0,12)};
 readonly C.WrapPanel cards=new();
 JellyfinService? service;
 string serverUrl="";
 List<JsonNode> collections=new();
 bool busy;
 readonly global::Updater updater=new();
 bool installing;
 Func<bool>? draftChanged;
 string serverId="";
 int generation;
 static M.Brush Brush(string hex)=>(M.Brush)new M.BrushConverter().ConvertFromString(hex)!;
 static string S(JsonNode n,string key)=>JellyfinService.S(n,key);
 public CollectionWindow(){
 Title="Jellyfin Collection Manager — v"+updater.Installed;Width=1400;Height=900;MinWidth=900;MinHeight=600;
 Background=Brush("#101822");Foreground=Brush("#E8F2FF");FontFamily=new M.FontFamily("Segoe UI");FontSize=14;
 Content=root;
 ApplyTheme();
 var menu=new C.Menu{Background=Brush("#202E40"),Foreground=Brush("#E8F2FF")};
 C.DockPanel.SetDock(menu,C.Dock.Top);root.Children.Add(menu);
 void MenuGroup(string label,params (string Name,Func<Task> Action)[] entries){var group=new C.MenuItem{Header=label};foreach(var entry in entries){var item=new C.MenuItem{Header=entry.Name};item.Click+=async (_,_)=>await Run(async()=>{if(DiscardDraft())await entry.Action();});group.Items.Add(item);}menu.Items.Add(group);}
 MenuGroup("File",("New collection",NewCollection),("Refresh",LoadCollections));
 var fileMenu=(C.MenuItem)menu.Items[0];fileMenu.Items.Add(new C.Separator());var exit=new C.MenuItem{Header="Exit"};exit.Click+=(_,_)=>Close();fileMenu.Items.Add(exit);
 MenuGroup("Tools",("Smart collections",SmartCollections),("Duplicates",Duplicates),("Artwork",ArtworkManager),("Backup & restore",Backups));
 MenuGroup("Settings",("Connection",()=>{Settings();return Task.CompletedTask;}),("Updates",Updates));
 C.DockPanel.SetDock(status,C.Dock.Bottom);root.Children.Add(status);
 sidebar.Width=220;SizeChanged+=(_,_)=>sidebar.Width=ActualWidth<1100?180:220;sidebar.Background=Brush("#152131");sidebar.Margin=new W.Thickness(0,0,12,0);
 var navScroll=new C.ScrollViewer{Content=sidebar,VerticalScrollBarVisibility=C.ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=C.ScrollBarVisibility.Disabled};C.DockPanel.SetDock(navScroll,C.Dock.Left);root.Children.Add(navScroll);
 sidebar.Children.Add(Heading("Jellyfin",24));sidebar.Children.Add(Heading("Collection Manager",15));
 Nav("Dashboard",DashboardAsync);
 Nav("Collections",LoadCollections);
 Nav("New Collection",NewCollection);
 Nav("Smart Collections",SmartCollections);
 Nav("Duplicates",Duplicates);
 Nav("Artwork Manager",ArtworkManager);
 Nav("Bulk Artwork",BulkArtwork);
 Nav("Backup & Restore",Backups);
 Nav("Update Center",Updates);
 Nav("Settings",()=>{Settings();return Task.CompletedTask;});
 var scroll=new C.ScrollViewer{Content=body,VerticalScrollBarVisibility=C.ScrollBarVisibility.Auto};
 body.Margin=new W.Thickness(20);root.Children.Add(scroll);
 search.TextChanged+=(_,_)=>RenderCards();
 Loaded+=async (_,_)=>await Run(async()=>{var c=JellyfinService.LoadConnection();if(c.Key.Length==0){Settings();return;}await Connect(c.Url,c.Key);await DashboardAsync();});
 Loaded+=async (_,_)=>{try{if(await updater.Check())status.Text="Update available: "+updater.Available;}catch{}};
 Closing+=async (_,e)=>{
 if(installing)return;
 if(busy){e.Cancel=true;return;}
 if(!DiscardDraft()){e.Cancel=true;return;}
 if(updater.Available.Length==0)return;
 var choice=W.MessageBox.Show(this,"Install "+updater.Available+" before exiting and restart?","Update available",W.MessageBoxButton.YesNoCancel);
 if(choice==W.MessageBoxResult.Cancel){e.Cancel=true;return;}
 if(choice==W.MessageBoxResult.No)return;
 e.Cancel=true;
 await Run(async()=>{status.Text="Downloading and verifying update...";await updater.Prepare();installing=true;Close();});
 };
 Closed+=(_,_)=>service?.Dispose();
 }
 void ApplyTheme(){
 var style=new W.Style(typeof(C.Button));
 var template=new C.ControlTemplate(typeof(C.Button));
 var border=new W.FrameworkElementFactory(typeof(C.Border));border.Name="Surface";
 border.SetValue(C.Border.CornerRadiusProperty,new W.CornerRadius(9));
 border.SetBinding(C.Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=System.Windows.Data.RelativeSource.TemplatedParent});
 var presenter=new W.FrameworkElementFactory(typeof(C.ContentPresenter));
 presenter.SetValue(W.FrameworkElement.HorizontalAlignmentProperty,W.HorizontalAlignment.Center);
 presenter.SetValue(W.FrameworkElement.VerticalAlignmentProperty,W.VerticalAlignment.Center);
 presenter.SetBinding(W.FrameworkElement.MarginProperty,new System.Windows.Data.Binding("Padding"){RelativeSource=System.Windows.Data.RelativeSource.TemplatedParent});
 border.AppendChild(presenter);template.VisualTree=border;
 var hover=new W.Trigger{Property=W.UIElement.IsMouseOverProperty,Value=true};hover.Setters.Add(new W.Setter(W.UIElement.OpacityProperty,.86,"Surface"));template.Triggers.Add(hover);
 var pressed=new W.Trigger{Property=C.Primitives.ButtonBase.IsPressedProperty,Value=true};pressed.Setters.Add(new W.Setter(W.UIElement.OpacityProperty,.65,"Surface"));template.Triggers.Add(pressed);
 var disabled=new W.Trigger{Property=W.UIElement.IsEnabledProperty,Value=false};disabled.Setters.Add(new W.Setter(W.UIElement.OpacityProperty,.5,"Surface"));template.Triggers.Add(disabled);
 style.Setters.Add(new W.Setter(C.Control.TemplateProperty,template));style.Setters.Add(new W.Setter(C.Control.BackgroundProperty,Brush("#304E68")));style.Setters.Add(new W.Setter(C.Control.ForegroundProperty,Brush("#FFFFFF")));Resources[typeof(C.Button)]=style;
 foreach(var type in new[]{typeof(C.TextBox),typeof(C.PasswordBox),typeof(C.ListBox),typeof(C.ComboBox),typeof(C.MenuItem)}){
 var input=new W.Style(type);input.Setters.Add(new W.Setter(C.Control.ForegroundProperty,Brush("#172333")));input.Setters.Add(new W.Setter(C.Control.BackgroundProperty,Brush("#E8EEF5")));Resources[type]=input;
 }
 }
 C.TextBlock Heading(string text,int size=28)=>new(){Text=text,FontSize=size,FontWeight=W.FontWeights.SemiBold,Margin=new W.Thickness(8,12,8,12),TextWrapping=W.TextWrapping.Wrap};
 C.Button Button(string text,Func<Task> action){
 var b=new C.Button{Content=text,Padding=new W.Thickness(14,10,14,10),Margin=new W.Thickness(6),Background=Brush("#304E68"),Foreground=Brush("#FFFFFF"),BorderThickness=new W.Thickness(0)};
 b.Click+=async (_,_)=>await Run(action);return b;
 }
 void Nav(string text,Func<Task> action)=>sidebar.Children.Add(Button(text,async()=>{if(!DiscardDraft())return;await action();}));
 bool DiscardDraft(){if(draftChanged?.Invoke()==true&&W.MessageBox.Show(this,"Discard unsaved membership changes?","Unsaved changes",W.MessageBoxButton.YesNo)!=W.MessageBoxResult.Yes)return false;draftChanged=null;return true;}
 async Task Run(Func<Task> action){
 if(busy)return;busy=true;root.IsEnabled=false;
 try{await action();}catch(Exception e){status.Text="Operation failed: "+e.Message;W.MessageBox.Show(this,e.Message,"Jellyfin Collection Manager");}
 finally{root.IsEnabled=true;busy=false;}
 }
 void Page(string title){generation++;body.Children.Clear();body.Children.Add(Heading(title));}
 async Task Connect(string url,string key){
 var candidate=new JellyfinService(url,key);
 try{var info=await candidate.Get("System/Info");service?.Dispose();service=candidate;serverUrl=url.Trim();serverId=S(info,"Id");cache.Clear();collections.Clear();status.Text="Connected to Jellyfin "+S(info,"Version");}
 catch{candidate.Dispose();throw;}
 }
 void Settings(){
 Page("Connection settings");var c=JellyfinService.LoadConnection();
 var url=new C.TextBox{Text=c.Url,Margin=new W.Thickness(8),Padding=new W.Thickness(8)};
 var key=new C.PasswordBox{Password=c.Key,Margin=new W.Thickness(8),Padding=new W.Thickness(8)};
 body.Children.Add(Heading("Server URL",16));body.Children.Add(url);body.Children.Add(Heading("API key",16));body.Children.Add(key);
 body.Children.Add(Button("Test and save connection",async()=>{await Connect(url.Text.Trim(),key.Password.Trim());JellyfinService.SaveConnection(url.Text.Trim(),key.Password.Trim());await LoadCollections();}));
 }
 async Task DashboardAsync(){
 if(service==null){Settings();return;}
 collections=await service.Collections();
 var (movies,series,episodes)=await service.DashboardCounts(collections,msg=>status.Text=msg);
 Page("Dashboard");
 var stats=new C.WrapPanel();
 foreach(var stat in new[]{("Collections",collections.Count),("Movies",movies),("TV series",series),("Episodes",episodes)}){
 var stack=new C.StackPanel{Width=190};stack.Children.Add(Heading(stat.Item2.ToString("N0"),36));stack.Children.Add(Heading(stat.Item1,16));
 stats.Children.Add(new C.Border{Background=Brush("#202E40"),CornerRadius=new W.CornerRadius(12),Margin=new W.Thickness(6),Padding=new W.Thickness(12),Child=stack});
 }
 body.Children.Add(stats);body.Children.Add(Heading("Unique media items across libraries and collections • refreshed "+DateTime.Now.ToString("g"),14));body.Children.Add(Button("Refresh statistics",DashboardAsync));body.Children.Add(Heading("Quick actions",20));
 var actions=new C.WrapPanel();actions.Children.Add(Button("Browse collections",LoadCollections));actions.Children.Add(Button("Create collection",NewCollection));actions.Children.Add(Button("Find smart collections",SmartCollections));actions.Children.Add(Button("Manage artwork",ArtworkManager));actions.Children.Add(Button("Create backup",Backups));body.Children.Add(actions);
 body.Children.Add(Heading("Collection library",20));var shelf=new C.WrapPanel();body.Children.Add(shelf);int g=generation;
 foreach(var item in collections.OrderBy(x=>S(x,"Name")).Take(12)){
 var panel=new C.StackPanel{Width=135};var image=new C.Image{Height=195,Stretch=M.Stretch.UniformToFill};panel.Children.Add(image);panel.Children.Add(Heading(S(item,"Name"),14));var b=Button("",()=>Edit(item));b.Content=panel;shelf.Children.Add(b);_=LoadImage(image,S(item,"Id"),g);
 }
 }
 async Task<List<JsonNode>?> SelectLibraryMedia(string fields=""){
 if(service==null)return null;
 var folders=(await service.Get("Library/VirtualFolders")).AsArray().OfType<JsonNode>().Where(x=>S(x,"ItemId").Length>0).OrderBy(x=>S(x,"Name")).ToArray();
 var dialog=new W.Window{Owner=this,Title="Select libraries to include",Width=560,Height=540,WindowStartupLocation=W.WindowStartupLocation.CenterOwner,Background=Brush("#101822"),Foreground=Brush("#E8F2FF")};
 var panel=new C.DockPanel{Margin=new W.Thickness(16)};var footer=new C.StackPanel();C.DockPanel.SetDock(footer,C.Dock.Bottom);panel.Children.Add(footer);
 var note=new C.TextBlock{Text="Only checked libraries will supply titles. Leave private or hidden libraries unchecked. This does not change Jellyfin user permissions.",TextWrapping=W.TextWrapping.Wrap,Margin=new W.Thickness(6)};C.DockPanel.SetDock(note,C.Dock.Top);panel.Children.Add(note);
 var checks=new C.StackPanel();var options=folders.Select(x=>new C.CheckBox{Content=S(x,"Name"),Tag=S(x,"ItemId"),Foreground=Brush("#E8F2FF"),Margin=new W.Thickness(8),IsChecked=false}).ToArray();foreach(var option in options)checks.Children.Add(option);
 panel.Children.Add(new C.ScrollViewer{Content=checks,VerticalScrollBarVisibility=C.ScrollBarVisibility.Auto});
 var all=new C.Button{Content="Select all libraries",Margin=new W.Thickness(4)};all.Click+=(_,_)=>{foreach(var option in options)option.IsChecked=true;};footer.Children.Add(all);
 var none=new C.Button{Content="Clear selection",Margin=new W.Thickness(4)};none.Click+=(_,_)=>{foreach(var option in options)option.IsChecked=false;};footer.Children.Add(none);
 var go=new C.Button{Content="Scan selected libraries",Margin=new W.Thickness(4),IsDefault=true};go.Click+=(_,_)=>{if(!options.Any(x=>x.IsChecked==true)){W.MessageBox.Show(dialog,"Select at least one library.");return;}dialog.DialogResult=true;};footer.Children.Add(go);
 var cancel=new C.Button{Content="Cancel",IsCancel=true,Margin=new W.Thickness(4)};footer.Children.Add(cancel);dialog.Content=panel;
 if(dialog.ShowDialog()!=true)return null;
 var result=new Dictionary<string,JsonNode>(StringComparer.OrdinalIgnoreCase);
 foreach(var option in options.Where(x=>x.IsChecked==true)){
 status.Text="Scanning "+option.Content;
 var rows=await service.Items("ParentId="+Uri.EscapeDataString((string)option.Tag)+"&IncludeItemTypes=Movie,Series&GroupItemsIntoCollections=false&CollapseBoxSetItems=false"+fields);
 foreach(var row in rows){var id=S(row,"Id");if(id.Length>0&&(S(row,"Type")=="Movie"||S(row,"Type")=="Series"))result[id]=row;}
 }
 return result.Values.ToList();
 }
 async Task NewCollection(){
 if(service==null){Settings();return;}
 var media=await SelectLibraryMedia();if(media==null)return;
 Page("Create collection");var name=new C.TextBox{Margin=new W.Thickness(6)};var filter=new C.TextBox{Margin=new W.Thickness(6)};var list=new C.ListBox{Height=450,SelectionMode=C.SelectionMode.Extended,DisplayMemberPath="Value"};var chosen=new Dictionary<string,string>();
 var count=Heading("0 selected",16);
 void Refresh(){list.ItemsSource=media.Where(x=>S(x,"Name").Contains(filter.Text,StringComparison.OrdinalIgnoreCase)).Select(x=>new KeyValuePair<string,string>(S(x,"Id"),S(x,"Name"))).OrderBy(x=>x.Value).ToArray();count.Text=chosen.Count+" selected";}
 body.Children.Add(Heading("Collection name",16));body.Children.Add(name);body.Children.Add(Heading("Search media",16));body.Children.Add(filter);body.Children.Add(list);body.Children.Add(count);
 filter.TextChanged+=(_,_)=>Refresh();
 body.Children.Add(Button("Add highlighted media",()=>{foreach(var x in list.SelectedItems.Cast<KeyValuePair<string,string>>())chosen[x.Key]=x.Value;count.Text=chosen.Count+" selected";return Task.CompletedTask;}));
 body.Children.Add(Button("Clear selection",()=>{chosen.Clear();count.Text="0 selected";return Task.CompletedTask;}));
 body.Children.Add(Button("Review and create",async()=>{
 if(string.IsNullOrWhiteSpace(name.Text)||chosen.Count==0)throw new InvalidOperationException("Enter a name and add media.");
 if(W.MessageBox.Show(this,"Create "+name.Text+" with "+chosen.Count+" members? Collection metadata visibility may vary by user.\n"+string.Join("\n",chosen.Values.Take(30)),"Confirm",W.MessageBoxButton.YesNo)!=W.MessageBoxResult.Yes)return;
 await service.CreateCollection(name.Text,chosen.Keys.ToArray());draftChanged=null;await LoadCollections();
 }));draftChanged=()=>chosen.Count>0||name.Text.Length>0;Refresh();
 }
 async Task LoadCollections(){
 if(service==null){Settings();return;}
 collections=await service.Collections();Page("Collections");
 body.Children.Add(search);body.Children.Add(cards);RenderCards();
 status.Text=collections.Count+" collections loaded";
 }
 void RenderCards(){
 if(!body.Children.Contains(cards))return;
 cards.Children.Clear();int g=++generation;
 foreach(var item in collections.Where(x=>S(x,"Name").Contains(search.Text,StringComparison.OrdinalIgnoreCase)).OrderBy(x=>S(x,"Name"))){
 var panel=new C.StackPanel{Width=ActualWidth<1100?132:165};
 var image=new C.Image{Height=ActualWidth<1100?198:247,Stretch=M.Stretch.UniformToFill};
 panel.Children.Add(new C.Border{Background=Brush("#101822"),CornerRadius=new W.CornerRadius(8),ClipToBounds=true,Child=image});panel.Children.Add(new C.TextBlock{Text=S(item,"Name"),Height=48,TextTrimming=W.TextTrimming.CharacterEllipsis,TextWrapping=W.TextWrapping.Wrap,Margin=new W.Thickness(6),Foreground=Brush("#E8F2FF")});
 var button=Button("",()=>Edit(item));button.Content=panel;button.ToolTip=S(item,"Name");button.Background=Brush("#202E40");cards.Children.Add(button);
 _=LoadImage(image,S(item,"Id"),g);
 }
 }
 readonly System.Threading.SemaphoreSlim imageSlots=new(4);
 readonly Dictionary<string,BitmapImage> cache=new();
 async Task LoadImage(C.Image target,string id,int g){
 await imageSlots.WaitAsync();
 try{
 if(g!=generation||service==null)return;
 if(!cache.TryGetValue(id,out var bitmap)){
 var bytes=await service.Image(id);if(bytes==null||g!=generation)return;
 using var stream=new MemoryStream(bytes);bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();
 if(cache.Count>=500)cache.Clear();cache[id]=bitmap;
 }if(g==generation)target.Source=bitmap;
 }catch{}finally{imageSlots.Release();}
 }
 async Task SmartCollections(){
 if(service==null){Settings();return;}
 var media=await SelectLibraryMedia("&Fields=Genres,Studios,Tags,People");if(media==null)return;
 var suggestions=CollectionAnalysis.Suggest(media);
 Page("Smart Collections");
 var category=new C.ComboBox{Margin=new W.Thickness(6),ItemsSource=new[]{"All","Genre","Studio","Actor","Director","Decade","Tag","Franchise candidate"},SelectedIndex=0};
 var list=new C.ListBox{Height=460};
 var detail=new C.TextBlock{TextWrapping=W.TextWrapping.Wrap,Margin=new W.Thickness(8)};
 var names=media.GroupBy(x=>S(x,"Id")).ToDictionary(x=>x.Key,x=>S(x.First(),"Name"));
 void Refresh(){list.ItemsSource=suggestions.Where(x=>category.SelectedIndex==0||x.Category==(string)category.SelectedItem).Select(x=>new C.ListBoxItem{Content=x.Name+" — "+x.Category+" ("+x.Members.Length+")",Tag=x}).ToArray();}
 category.SelectionChanged+=(_,_)=>Refresh();
 list.SelectionChanged+=(_,_)=>{if(list.SelectedItem is C.ListBoxItem row&&row.Tag is CollectionAnalysis.Suggestion suggestion)detail.Text=string.Join(" • ",suggestion.Members.Select(id=>names.GetValueOrDefault(id,id)));else detail.Text="";};
 body.Children.Add(category);body.Children.Add(list);body.Children.Add(Heading("Membership preview",16));body.Children.Add(detail);
 body.Children.Add(Button("Create selected collection",async()=>{
 if(list.SelectedItem is not C.ListBoxItem row||row.Tag is not CollectionAnalysis.Suggestion suggestion)throw new InvalidOperationException("Select a suggestion first.");
 if(W.MessageBox.Show(this,"Create "+suggestion.Name+" with "+suggestion.Members.Length+" members? Collection metadata may be visible to restricted users.","Confirm",W.MessageBoxButton.YesNo)!=W.MessageBoxResult.Yes)return;
 await service.CreateCollection(suggestion.Name,suggestion.Members);await LoadCollections();
 }));Refresh();
 }
 async Task Duplicates(){
 if(service==null){Settings();return;}
 var rows=await service.Collections();
 var sets=new List<(string Name,string[] Members)>();
 foreach(var item in rows){status.Text="Checking "+S(item,"Name");var members=await service.Members(S(item,"Id"));if(members.Count>0)sets.Add((S(item,"Name"),members.Select(x=>S(x,"Id")).ToArray()));}
 Page("Duplicate and overlapping collections");
 var matches=CollectionAnalysis.Duplicates(sets);
 body.Children.Add(Heading(matches.Count+" potential matches",18));
 body.Children.Add(new C.TextBlock{Text="Read-only analysis. Collections with unavailable membership are excluded.",TextWrapping=W.TextWrapping.Wrap});
 foreach(var match in matches)body.Children.Add(Heading(match.First+" / "+match.Second+" — "+match.Similarity.ToString("P0")+" overlap ("+match.Shared+" shared)",16));
 status.Text="Duplicate analysis complete: "+sets.Count+" collections checked.";
 }
 static BitmapImage Decode(byte[] bytes){
 using var stream=new MemoryStream(bytes);var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=stream;bitmap.EndInit();bitmap.Freeze();return bitmap;
 }
 async Task<bool> ApproveArtwork(string id,string type,string name,byte[] bytes){
 var bitmap=Decode(bytes);
 var preview=new W.Window{Owner=this,Title="Approve "+type+" — "+name,Width=680,Height=620,WindowStartupLocation=W.WindowStartupLocation.CenterOwner};
 var panel=new C.DockPanel();var approve=new C.Button{Content="Approve and upload (existing artwork backed up)",Padding=new W.Thickness(12)};C.DockPanel.SetDock(approve,C.Dock.Bottom);panel.Children.Add(approve);panel.Children.Add(new C.Image{Source=bitmap,Stretch=M.Stretch.Uniform});preview.Content=panel;approve.Click+=(_,_)=>preview.DialogResult=true;
 if(preview.ShowDialog()!=true)return false;
 int width=type=="Backdrop"?1280:800,height=type=="Backdrop"?720:1200;
 var visual=new M.DrawingVisual();using(var dc=visual.RenderOpen()){dc.DrawRectangle(M.Brushes.Black,null,new W.Rect(0,0,width,height));double scale=Math.Min((double)width/bitmap.PixelWidth,(double)height/bitmap.PixelHeight);double w=bitmap.PixelWidth*scale,h=bitmap.PixelHeight*scale;dc.DrawImage(bitmap,new W.Rect((width-w)/2,(height-h)/2,w,h));}
 var target=new RenderTargetBitmap(width,height,96,96,M.PixelFormats.Pbgra32);target.Render(visual);
 var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(target));using var ms=new MemoryStream();encoder.Save(ms);
 await service!.UploadImage(id,type,ms.ToArray(),"image/png");cache.Remove(id);return true;
 }
 async Task BulkArtwork(){
 if(service==null){Settings();return;}
 Page("Bulk missing artwork");var missing=new List<(string Id,string Name,string Type)>();
 foreach(var item in await service.Collections())foreach(var type in new[]{"Primary","Backdrop"}){
 status.Text="Checking "+S(item,"Name")+" "+type;
 if(await service.Image(S(item,"Id"),type)==null)missing.Add((S(item,"Id"),S(item,"Name"),type));
 }
 var list=new C.ListBox{Height=420,SelectionMode=C.SelectionMode.Extended};for(int i=0;i<missing.Count;i++)list.Items.Add(new C.ListBoxItem{Content=missing[i].Name+" — "+missing[i].Type,Tag=i});body.Children.Add(Heading(missing.Count+" missing images",20));body.Children.Add(list);
 body.Children.Add(Button("Select all missing",()=>{list.SelectAll();return Task.CompletedTask;}));
 var provider=new C.ComboBox{ItemsSource=new[]{"Local title covers","TMDB exact matches"},SelectedIndex=0,Margin=new W.Thickness(6)};body.Children.Add(provider);
 body.Children.Add(Button("Process selected missing artwork",async()=>{
 var indices=list.SelectedItems.Cast<C.ListBoxItem>().Select(x=>(int)x.Tag).ToArray();if(indices.Length==0)return;
 if(W.MessageBox.Show(this,"Process "+indices.Length+" images using "+provider.SelectedItem+"? Each image requires approval; existing artwork is skipped.","Confirm",W.MessageBoxButton.YesNo)!=W.MessageBoxResult.Yes)return;
 var report=new List<string>();
 foreach(var i in indices){var row=missing[i];try{
 if(await service.Image(row.Id,row.Type)!=null){report.Add("Already exists: "+row.Name+" "+row.Type);continue;}
 if(await ApproveArtwork(row.Id,row.Type,row.Name,(provider.SelectedIndex==0?ArtworkProviders.Local(row.Name,row.Type=="Backdrop"):await ArtworkProviders.Tmdb(row.Name,row.Type=="Backdrop",ArtworkProviders.Secret()))))report.Add("Uploaded: "+row.Name+" "+row.Type);else report.Add("Skipped: "+row.Name+" "+row.Type);
 }catch(Exception e){report.Add("Failed: "+row.Name+" — "+e.Message);}}
 W.MessageBox.Show(this,string.Join(Environment.NewLine,report),"Bulk results");await BulkArtwork();
 }));
 status.Text="Missing artwork scan complete.";
 }
 async Task ArtworkManager(){
 if(service==null){Settings();return;}
 collections=await service.Collections();Page("Artwork Manager");
 var picker=new C.ComboBox{ItemsSource=collections.OrderBy(x=>S(x,"Name")).Select(x=>new C.ComboBoxItem{Content=S(x,"Name"),Tag=S(x,"Id")}).ToArray(),Margin=new W.Thickness(6)};
 body.Children.Add(picker);
 var gallery=new C.Grid();gallery.ColumnDefinitions.Add(new C.ColumnDefinition{Width=new W.GridLength(1,W.GridUnitType.Star)});gallery.ColumnDefinitions.Add(new C.ColumnDefinition{Width=new W.GridLength(2,W.GridUnitType.Star)});
 var poster=new C.Image{Height=360,Stretch=M.Stretch.Uniform};var backdrop=new C.Image{Height=360,Stretch=M.Stretch.Uniform};
 var left=new C.StackPanel();var right=new C.StackPanel();left.Children.Add(Heading("Poster",18));left.Children.Add(poster);right.Children.Add(Heading("Backdrop",18));right.Children.Add(backdrop);
 C.Grid.SetColumn(right,1);gallery.Children.Add(left);gallery.Children.Add(right);body.Children.Add(gallery);
 string Id()=>picker.SelectedItem is C.ComboBoxItem row?(string)row.Tag:throw new InvalidOperationException("Select a collection.");
 async Task Refresh(){
 var id=Id();poster.Source=null;backdrop.Source=null;
 var p=await service.Image(id,"Primary");var b=await service.Image(id,"Backdrop");
 if(p!=null)poster.Source=Decode(p);if(b!=null)backdrop.Source=Decode(b);
 }
 async Task Replace(string type){
 var id=Id();var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Images|*.jpg;*.jpeg;*.png"};
 if(dialog.ShowDialog(this)!=true)return;
 var bytes=File.ReadAllBytes(dialog.FileName);var bitmap=Decode(bytes);
 var preview=new W.Window{Owner=this,Title="Confirm "+type+" replacement",Width=680,Height=520,WindowStartupLocation=W.WindowStartupLocation.CenterOwner};
 var panel=new C.DockPanel();var confirm=new C.Button{Content="Upload artwork",Padding=new W.Thickness(12)};C.DockPanel.SetDock(confirm,C.Dock.Bottom);panel.Children.Add(confirm);panel.Children.Add(new C.Image{Source=bitmap,Stretch=M.Stretch.Uniform});preview.Content=panel;confirm.Click+=(_,_)=>preview.DialogResult=true;
 if(preview.ShowDialog()!=true)return;
 var mime=Path.GetExtension(dialog.FileName).Equals(".png",StringComparison.OrdinalIgnoreCase)?"image/png":"image/jpeg";
 await service.UploadImage(id,type,bytes,mime);cache.Remove(id);await Refresh();status.Text="Artwork uploaded.";
 }
 left.Children.Add(Button("Replace poster",()=>Replace("Primary")));right.Children.Add(Button("Replace backdrop",()=>Replace("Backdrop")));
  body.Children.Add(Button("Load selected artwork",Refresh));
 var kind=new C.ComboBox{ItemsSource=new[]{"Primary","Backdrop"},SelectedIndex=0,Margin=new W.Thickness(6)};
 var token=new C.PasswordBox{Password=ArtworkProviders.Secret(),Margin=new W.Thickness(6)};
 var url=new C.TextBox{Margin=new W.Thickness(6)};
 string Name()=>((C.ComboBoxItem)picker.SelectedItem).Content.ToString()!;
 string Kind()=>kind.SelectedItem!.ToString()!;
 body.Children.Add(Heading("Artwork providers",20));body.Children.Add(kind);
 body.Children.Add(Heading("TMDB read token (stored locally)",14));body.Children.Add(token);
 body.Children.Add(Button("Save TMDB token",()=>{ArtworkProviders.Secret(token.Password.Trim());status.Text="Token saved locally.";return Task.CompletedTask;}));
 body.Children.Add(Button("Find TMDB artwork",async()=>{if(await ApproveArtwork(Id(),Kind(),Name(),await ArtworkProviders.Tmdb(Name(),Kind()=="Backdrop",token.Password.Trim())))await Refresh();}));
 body.Children.Add(Button("Open TPDb search",()=>{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://theposterdb.com/search?term="+Uri.EscapeDataString(Name())){UseShellExecute=true});return Task.CompletedTask;}));
 body.Children.Add(Heading("Direct image URL (TPDb or other HTTPS image)",14));body.Children.Add(url);
 body.Children.Add(Button("Preview URL artwork",async()=>{if(await ApproveArtwork(Id(),Kind(),Name(),await ArtworkProviders.Download(url.Text.Trim())))await Refresh();}));
  var aiKey=new C.PasswordBox{Password=ArtworkProviders.Secret(provider:"openai"),Margin=new W.Thickness(6)};
 body.Children.Add(Heading("Optional OpenAI image API (paid)",14));body.Children.Add(aiKey);
 body.Children.Add(Button("Save OpenAI key",()=>{ArtworkProviders.Secret(aiKey.Password.Trim(),"openai");return Task.CompletedTask;}));
 body.Children.Add(Button("Generate original AI artwork",async()=>{
 if(W.MessageBox.Show(this,"Send this collection name to OpenAI and generate one image? API charges may apply.","Confirm paid request",W.MessageBoxButton.YesNo)!=W.MessageBoxResult.Yes)return;
 if(await ApproveArtwork(Id(),Kind(),Name(),await ArtworkProviders.Generate(Name(),Kind()=="Backdrop",aiKey.Password.Trim())))await Refresh();
 }));
 body.Children.Add(Button("Generate free local title cover",async()=>{if(await ApproveArtwork(Id(),Kind(),Name(),ArtworkProviders.Local(Name(),Kind()=="Backdrop")))await Refresh();}));
 if(picker.Items.Count>0){picker.SelectedIndex=0;await Refresh();}
 }
 record ArtRequest(string RequestId,string Collection,string Kind,string FileName,string Prompt);
 async Task ChatArtwork(){
 if(service==null){Settings();return;}
 var rows=(await service.Collections()).SelectMany(item=>new[]{false,true}.Select(wide=>{
 var id=S(item,"Id");var name=S(item,"Name");
 var requestId=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(serverUrl+"|"+id+"|"+wide)))[..20];
 var kind=wide?"Backdrop":"Poster";
 var request=new ArtRequest(requestId,name,kind,requestId+".png","Create entirely original cinematic thematic artwork for "+name+". "+(wide?"1280 x 720 landscape, no text.":"800 x 1200 portrait, exact collection title.")+" No recognizable actors, franchise logos, existing posters or film scenes. Save as "+requestId+".png.");
 return (Id:id,Wide:wide,Request:request);
 })).ToArray();
 Page("ChatGPT Artwork");
 var list=new C.ListBox{Height=480,SelectionMode=C.SelectionMode.Extended};
 foreach(var row in rows)list.Items.Add(row.Request.Collection+" — "+row.Request.Kind+" — "+row.Request.RequestId);
 body.Children.Add(list);
 body.Children.Add(Button("Select all requests",()=>{list.SelectAll();return Task.CompletedTask;}));
 body.Children.Add(Button("Export selected JSON requests",async()=>{
 var selected=list.SelectedItems.Cast<string>().Select(x=>rows[list.Items.IndexOf(x)].Request).ToArray();
 if(selected.Length==0)return;
 if(W.MessageBox.Show(this,"Export selected collection names? Review for private names before sharing.","Privacy",W.MessageBoxButton.YesNo)!=W.MessageBoxResult.Yes)return;
 var d=new Microsoft.Win32.SaveFileDialog{Filter="JSON|*.json",FileName="ChatGPT-Artwork-Requests.json"};
 if(d.ShowDialog(this)==true)await File.WriteAllTextAsync(d.FileName,System.Text.Json.JsonSerializer.Serialize(new{Instructions="Generate each image individually using the exact FileName. Mark unavailable requests and continue.",Requests=selected},new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
 }));
 body.Children.Add(Button("Import matching artwork files",async()=>{
 var d=new Microsoft.Win32.OpenFileDialog{Filter="Images|*.png;*.jpg;*.jpeg",Multiselect=true};
 if(d.ShowDialog(this)!=true)return;
 var report=new List<string>();
 foreach(var path in d.FileNames){
 var row=rows.FirstOrDefault(x=>x.Request.RequestId.Equals(Path.GetFileNameWithoutExtension(path),StringComparison.OrdinalIgnoreCase));
 if(row.Request==null){report.Add("Unmatched: "+Path.GetFileName(path));continue;}
 try{
 var source=Decode(File.ReadAllBytes(path));int width=row.Wide?1280:800,height=row.Wide?720:1200;
 var visual=new M.DrawingVisual();using(var dc=visual.RenderOpen()){
 dc.DrawRectangle(M.Brushes.Black,null,new W.Rect(0,0,width,height));
 double scale=Math.Min((double)width/source.PixelWidth,(double)height/source.PixelHeight);
 double w=source.PixelWidth*scale,h=source.PixelHeight*scale;dc.DrawImage(source,new W.Rect((width-w)/2,(height-h)/2,w,h));
 }
 var target=new RenderTargetBitmap(width,height,96,96,M.PixelFormats.Pbgra32);target.Render(visual);
 var preview=new W.Window{Owner=this,Title=row.Request.Collection+" — "+row.Request.Kind,Width=650,Height=600};
 var panel=new C.DockPanel();var approve=new C.Button{Content="Approve and upload",Padding=new W.Thickness(12)};C.DockPanel.SetDock(approve,C.Dock.Bottom);panel.Children.Add(approve);panel.Children.Add(new C.Image{Source=target,Stretch=M.Stretch.Uniform});preview.Content=panel;approve.Click+=(_,_)=>preview.DialogResult=true;
 if(preview.ShowDialog()!=true){report.Add("Skipped: "+row.Request.Collection);continue;}
 var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(target));using var ms=new MemoryStream();encoder.Save(ms);
 await service.UploadImage(row.Id,row.Wide?"Backdrop":"Primary",ms.ToArray(),"image/png");cache.Remove(row.Id);report.Add("Uploaded: "+row.Request.Collection+" "+row.Request.Kind);
 }catch(Exception e){report.Add("Failed: "+Path.GetFileName(path)+" — "+e.Message);}
 }
 W.MessageBox.Show(this,string.Join(Environment.NewLine,report),"Import results");
 }));
 }
 async Task Backups(){
 Page("Backup & Restore");
 if(service==null){body.Children.Add(Heading("Connect to Jellyfin first.",16));return;}
 var dir=JellyfinService.DataDirectory;Directory.CreateDirectory(dir);
 var available=await service.Collections();
 var picker=new C.ListBox{Height=220,SelectionMode=C.SelectionMode.Extended,ItemsSource=available.OrderBy(x=>S(x,"Name")).Select(x=>new C.ListBoxItem{Content=S(x,"Name"),Tag=x}).ToArray()};
 body.Children.Add(Heading("Create backup",20));body.Children.Add(picker);
 var includeArt=new C.CheckBox{Content="Include current poster and primary backdrop",IsChecked=true,Foreground=Brush("#E8F2FF"),Margin=new W.Thickness(8)};body.Children.Add(includeArt);
 body.Children.Add(Button("Select all collections",()=>{picker.SelectAll();return Task.CompletedTask;}));
 body.Children.Add(Button("Create selected backups",async()=>{
 var chosen=picker.SelectedItems.Cast<C.ListBoxItem>().Select(x=>(JsonNode)x.Tag).ToArray();
 if(chosen.Length==0)throw new InvalidOperationException("Select at least one collection.");
 if(W.MessageBox.Show(this,"Back up "+chosen.Length+" collections locally? No server changes will be made.","Create backup",W.MessageBoxButton.YesNo)!=W.MessageBoxResult.Yes)return;
 var count=await service.CreateBackup(chosen,includeArt.IsChecked==true,msg=>status.Text=msg);
 W.MessageBox.Show(this,count+" collection backups completed.","Backup complete");await Backups();
 }));
 body.Children.Add(Button("Open backup folder",()=>{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dir){UseShellExecute=true});return Task.CompletedTask;}));
 var list=new C.ListBox{Height=300,ItemsSource=Directory.GetFiles(dir,"membership-backup-*.json").OrderByDescending(File.GetLastWriteTime).ToArray()};
 body.Children.Add(Heading("Membership backups",18));body.Children.Add(list);
 body.Children.Add(Button("Restore selected membership",async()=>{
 if(list.SelectedItem is not string path)return;
 var data=JsonNode.Parse(File.ReadAllText(path))!;
 if(serverId.Length==0||S(data,"ServerId")!=serverId)throw new InvalidOperationException("Backup server identity does not match. Restore blocked.");
 var id=S(data,"Id");var name=S(data,"Name");
 var wanted=(data["Members"] as JsonArray??new JsonArray()).Select(x=>x?.ToString()??"").Where(x=>x.Length>0).ToArray();
 var current=(await service.Members(id)).Select(x=>S(x,"Id")).ToArray();
 if(W.MessageBox.Show(this,"Restore membership for "+name+"? Verify this backup belongs to the connected server.","Confirm",W.MessageBoxButton.YesNo)!=W.MessageBoxResult.Yes)return;
 await service.SaveMembership(id,name,current,wanted);status.Text="Membership restored and verified.";
 }));
 var artRoot=Path.Combine(dir,"artwork-backups");
 var art=new C.ListBox{Height=220,ItemsSource=Directory.Exists(artRoot)?Directory.GetFiles(artRoot,"metadata.json",SearchOption.AllDirectories):Array.Empty<string>()};
 body.Children.Add(Heading("Artwork backups",18));body.Children.Add(art);
 body.Children.Add(Button("Restore selected artwork",async()=>{
 if(art.SelectedItem is not string path)return;
 var data=JsonNode.Parse(File.ReadAllText(path))!;
 if(serverId.Length==0||S(data,"ServerId")!=serverId)throw new InvalidOperationException("Backup server identity does not match. Restore blocked.");
 if(W.MessageBox.Show(this,"Restore artwork for item "+S(data,"Id")+"? Verify the backup belongs to this server.","Confirm",W.MessageBoxButton.YesNo)!=W.MessageBoxResult.Yes)return;
 await service.UploadImage(S(data,"Id"),S(data,"Type"),File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(path)!,"original.image")),S(data,"Mime"));cache.Remove(S(data,"Id"));status.Text="Artwork restored.";
 }));
 }
 async Task Updates(){
 Page("Update Center");
 body.Children.Add(Heading("Installed version: "+updater.Installed,20));
 using var http=new System.Net.Http.HttpClient();http.DefaultRequestHeaders.UserAgent.ParseAdd("JellyfinCollectionManager/2.0");
 var release=JsonNode.Parse(await http.GetStringAsync("https://api.github.com/repos/combatengineer88/JellyfinCollectionManager/releases/latest"))!;
 body.Children.Add(Heading("Latest published release: "+S(release,"tag_name"),18));
 body.Children.Add(new C.TextBlock{Text=S(release,"body"),TextWrapping=W.TextWrapping.Wrap});
 if(await updater.Check())body.Children.Add(Button("Download, install and restart",async()=>{
 if(W.MessageBox.Show(this,"Install "+updater.Available+" and restart?","Update",W.MessageBoxButton.YesNo)!=W.MessageBoxResult.Yes)return;
 status.Text="Downloading and verifying update...";await updater.Prepare();installing=true;Close();
 }));
 body.Children.Add(Button("Open official releases",()=>{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://github.com/combatengineer88/JellyfinCollectionManager/releases"){UseShellExecute=true});return Task.CompletedTask;}));
 }
 async Task Edit(JsonNode item){
 if(service==null)return;
 var id=S(item,"Id");var name=S(item,"Name");
 var members=await service.Members(id);var original=members.Select(x=>S(x,"Id")).ToArray();
 var library=await service.Items("IncludeItemTypes=Movie,Series&GroupItemsIntoCollections=false");
 var folders=(await service.Get("Library/VirtualFolders")).AsArray().OfType<JsonNode>().Where(x=>S(x,"ItemId").Length>0).ToArray();
 var selected=members.ToDictionary(x=>S(x,"Id"),x=>S(x,"Name"));
 Page(name);
 var lists=new C.Grid();lists.ColumnDefinitions.Add(new C.ColumnDefinition());lists.ColumnDefinitions.Add(new C.ColumnDefinition());
 var available=new C.ListBox{Height=420,SelectionMode=C.SelectionMode.Extended,DisplayMemberPath="Value"};
 var current=new C.ListBox{Height=420,SelectionMode=C.SelectionMode.Extended,DisplayMemberPath="Value"};
 C.Grid.SetColumn(current,1);lists.Children.Add(available);lists.Children.Add(current);
 var filter=new C.TextBox{Margin=new W.Thickness(6),Padding=new W.Thickness(8)};
 var type=new C.ComboBox{ItemsSource=new[]{"All media","Movie","Series"},SelectedIndex=0,Margin=new W.Thickness(6)};
 var folder=new C.ComboBox{Margin=new W.Thickness(6)};folder.Items.Add(new C.ComboBoxItem{Content="All libraries",Tag=""});foreach(var f in folders)folder.Items.Add(new C.ComboBoxItem{Content=S(f,"Name"),Tag=S(f,"ItemId")});folder.SelectedIndex=0;
 draftChanged=()=>!selected.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(original);
 void Refresh(){available.ItemsSource=library.Where(x=>(type.SelectedIndex==0||S(x,"Type")==type.SelectedItem?.ToString())&&!selected.ContainsKey(S(x,"Id"))&&S(x,"Name").Contains(filter.Text,StringComparison.OrdinalIgnoreCase)).Select(x=>new KeyValuePair<string,string>(S(x,"Id"),S(x,"Name"))).OrderBy(x=>x.Value).ToArray();current.ItemsSource=selected.OrderBy(x=>x.Value).ToArray();}
 filter.TextChanged+=(_,_)=>Refresh();type.SelectionChanged+=(_,_)=>Refresh();
 folder.SelectionChanged+=async (_,_)=>await Run(async()=>{var fid=(folder.SelectedItem as C.ComboBoxItem)?.Tag?.ToString();library=await service.Items("IncludeItemTypes=Movie,Series&GroupItemsIntoCollections=false"+(string.IsNullOrEmpty(fid)?"":"&ParentId="+Uri.EscapeDataString(fid)));Refresh();});
 void Drag(C.ListBox from,C.ListBox to,bool add){from.PreviewMouseMove+=(_,e)=>{if(e.LeftButton==System.Windows.Input.MouseButtonState.Pressed&&from.SelectedItems.Count>0)W.DragDrop.DoDragDrop(from,new W.DataObject(add?"JCM-add":"JCM-remove",from.SelectedItems.Cast<KeyValuePair<string,string>>().ToArray()),W.DragDropEffects.Move);};to.AllowDrop=true;to.Drop+=(_,e)=>{if(e.Data.GetData(add?"JCM-add":"JCM-remove") is KeyValuePair<string,string>[] items){foreach(var x in items){if(add)selected[x.Key]=x.Value;else selected.Remove(x.Key);}Refresh();}};}
 Drag(available,current,true);Drag(current,available,false);
 body.Children.Add(folder);body.Children.Add(type);
 body.Children.Add(Heading("Available media / Current members",16));body.Children.Add(filter);body.Children.Add(lists);
 body.Children.Add(Button("Add selected media",()=>{foreach(var x in available.SelectedItems.Cast<KeyValuePair<string,string>>().ToArray())selected[x.Key]=x.Value;Refresh();return Task.CompletedTask;}));
 body.Children.Add(Button("Remove selected memberships",()=>{foreach(var x in current.SelectedItems.Cast<KeyValuePair<string,string>>().ToArray())selected.Remove(x.Key);Refresh();return Task.CompletedTask;}));
 body.Children.Add(Button("Review and save changes",async()=>{
 var add=selected.Keys.Except(original).Count();var remove=original.Except(selected.Keys).Count();
 if(W.MessageBox.Show(this,$"Add {add}, remove {remove} memberships? No media files will be deleted. Collection metadata visibility may vary by user.","Confirm",W.MessageBoxButton.YesNo)!=W.MessageBoxResult.Yes)return;
 await service.SaveMembership(id,name,original,selected.Keys);draftChanged=null;await LoadCollections();
 }));
 body.Children.Add(Button("Cancel and return",async()=>{if(DiscardDraft())await LoadCollections();}));Refresh();
 }
}
