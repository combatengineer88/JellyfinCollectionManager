using W = System.Windows;
using C = System.Windows.Controls;
using M = System.Windows.Media;
using System.Windows.Forms.Integration;

internal sealed class ModernShell : W.Window {
 readonly Updater updater=new();
 bool installing,allowClose,checking;
 async Task CheckUpdates(bool manual){
 if(checking||installing)return;checking=true;
 try{if(await updater.Check()){if(manual)W.MessageBox.Show("Update "+updater.Available+" available. You can install it now or when closing.");}
 else if(manual)W.MessageBox.Show("No newer stable release found. The release repository must be public.");}
 catch(Exception e){if(manual)W.MessageBox.Show(e.Message,"Update check failed");}
 finally{checking=false;}
 }
 async Task InstallUpdate(){
 if(installing||manager.IsBusy)return;
 installing=true;
 try{await updater.Prepare();allowClose=true;Close();}
 catch(Exception e){W.MessageBox.Show(e.Message,"Update failed");}
 finally{installing=false;}
 }
 readonly Manager manager = new(true);
 readonly W.Threading.DispatcherTimer timer = new();
 readonly C.TextBlock[] stats = new C.TextBlock[3];
 readonly C.TextBlock heading = new(){FontSize=26,FontWeight=W.FontWeights.SemiBold};
 readonly C.Grid content = new();
 readonly C.StackPanel dashboard = new(){Margin=new W.Thickness(24)};
 readonly WindowsFormsHost host = new();
 readonly Dictionary<string,C.Button> navigation = new();
 static M.SolidColorBrush Brush(string hex) => new((M.Color)M.ColorConverter.ConvertFromString(hex));
 C.Button Button(string label, Action action){var b=new C.Button{Content=label,Margin=new W.Thickness(0,0,0,8),Padding=new W.Thickness(14,10,14,10),Foreground=Brush("#E7F0F9"),Background=Brush("#223448"),BorderThickness=new W.Thickness(0),HorizontalContentAlignment=W.HorizontalAlignment.Left,Cursor=System.Windows.Input.Cursors.Hand};var template=new C.ControlTemplate(typeof(C.Button));var border=new W.FrameworkElementFactory(typeof(C.Border));border.SetValue(C.Border.CornerRadiusProperty,new W.CornerRadius(8));border.SetBinding(C.Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});var presenter=new W.FrameworkElementFactory(typeof(C.ContentPresenter));presenter.SetValue(W.FrameworkElement.MarginProperty,new W.Thickness(14,10,14,10));border.AppendChild(presenter);template.VisualTree=border;b.Template=template;b.Click+=(_,_)=>action();return b;}
 void Page(string page){heading.Text=page;dashboard.Visibility=page=="Dashboard"?W.Visibility.Visible:W.Visibility.Collapsed;host.Visibility=page=="Dashboard"?W.Visibility.Collapsed:W.Visibility.Visible;foreach(var n in navigation)n.Value.Background=Brush(n.Key==page?"#365B76":"#223448");if(page=="Suggested collections"||page=="Existing collections")manager.Command(page);}
 public ModernShell(){
 Title="Jellyfin Collection Manager 1.7.3"; Width=1450;Height=900;MinWidth=1000;MinHeight=650;WindowState=W.WindowState.Maximized;Background=Brush("#111C29");Foreground=Brush("#E7F0F9");FontFamily=new M.FontFamily("Segoe UI");
 var root=new C.DockPanel();Content=root;
 var menu=new C.Menu{Background=Brush("#223448"),Foreground=Brush("#E7F0F9")};C.DockPanel.SetDock(menu,C.Dock.Top);root.Children.Add(menu);
 void Menu(string name,params (string,Action)[] items){var m=new C.MenuItem{Header=name};foreach(var item in items){var i=new C.MenuItem{Header=item.Item1,Foreground=Brush("#E7F0F9"),Background=Brush("#223448")};i.Click+=(_,_)=>item.Item2();m.Items.Add(i);}menu.Items.Add(m);}
 Menu("File",("Scan libraries",()=>{Page("Suggested collections");manager.Command("Scan library");}),("Export CSV",()=>manager.Command("Export library")),("Exit",Close));
 Menu("View",("Dashboard",()=>Page("Dashboard")),("Card / list view",()=>manager.Command("Card / list view")));
 Menu("Tools",("New collection",()=>{Page("Suggested collections");manager.Command("New collection");}),("Upload poster",()=>manager.Command("Upload poster")),("Fill missing covers",()=>manager.Command("Fill missing covers")),("Backup / journals",()=>manager.Command("Backup / journals")));
 Menu("Settings",("Server connection",()=>manager.Command("Settings")));
 Menu("Help",("About",()=>W.MessageBox.Show("Jellyfin Collection Manager 1.7.3")));
 var nav=new C.StackPanel{Width=210,Margin=new W.Thickness(16)};C.DockPanel.SetDock(nav,C.Dock.Left);root.Children.Add(nav);
 nav.Children.Add(new C.TextBlock{Text="JELLYFIN",FontSize=24,FontWeight=W.FontWeights.Bold});nav.Children.Add(new C.TextBlock{Text="COLLECTION MANAGER",FontSize=11,Foreground=Brush("#68C7ED"),Margin=new W.Thickness(0,0,0,28)});
 foreach(var page in new[]{"Dashboard","Suggested collections","Existing collections"}){var b=Button(page,()=>Page(page));navigation[page]=b;nav.Children.Add(b);}
 nav.Children.Add(Button("Scan library",()=>{Page("Suggested collections");manager.Command("Scan library");}));
 nav.Children.Add(Button("Artwork Manager",()=>manager.Command("Artwork Manager")));
 nav.Children.Add(Button("Backup / journals",()=>manager.Command("Backup / journals")));
 nav.Children.Add(Button("Settings",()=>manager.Command("Settings"))); nav.Children.Add(Button("Check for updates",()=>_ = CheckUpdates(true))); nav.Children.Add(Button("Install update",()=>_ = InstallUpdate()));
 var main=new C.DockPanel{Margin=new W.Thickness(8,16,20,16)};root.Children.Add(main);heading.Margin=new W.Thickness(12,0,0,16);C.DockPanel.SetDock(heading,C.Dock.Top);main.Children.Add(heading);main.Children.Add(content);
 var panelHost=new System.Windows.Forms.Panel{Dock=System.Windows.Forms.DockStyle.Fill};manager.TopLevel=false;manager.FormBorderStyle=System.Windows.Forms.FormBorderStyle.None;manager.WindowState=System.Windows.Forms.FormWindowState.Normal;manager.Dock=System.Windows.Forms.DockStyle.Fill;panelHost.Controls.Add(manager);host.Child=panelHost;content.Children.Add(host);manager.Show();content.Children.Add(dashboard);
 dashboard.Children.Add(new C.TextBlock{Text="Library overview",FontSize=18,Margin=new W.Thickness(0,0,0,16)});
 var grid=new C.Primitives.UniformGrid{Columns=3};dashboard.Children.Add(grid);string[] labels={"MOVIES","TV SHOWS","COLLECTIONS"};
 for(int i=0;i<3;i++){var p=new C.StackPanel();p.Children.Add(new C.TextBlock{Text=labels[i],Foreground=Brush("#9BB5C9"),FontSize=12});stats[i]=new C.TextBlock{Text="0",FontSize=36,FontWeight=W.FontWeights.Bold};p.Children.Add(stats[i]);grid.Children.Add(new C.Border{Background=Brush("#223448"),CornerRadius=new W.CornerRadius(12),Padding=new W.Thickness(20),Margin=new W.Thickness(0,0,12,0),Child=p});}
 dashboard.Children.Add(new C.TextBlock{Text="Quick actions",FontSize=18,Margin=new W.Thickness(0,32,0,16)});
 var quick=new C.WrapPanel();dashboard.Children.Add(quick);foreach(var item in new[]{("Scan libraries","Scan library"),("Browse collections","Existing collections"),("Manage artwork","Artwork Manager")}){var b=Button(item.Item1,()=>{if(item.Item2=="Scan library"){Page("Suggested collections");manager.Command(item.Item2);}else if(item.Item2=="Existing collections")Page(item.Item2);else manager.Command(item.Item2);});b.Width=200;b.Margin=new W.Thickness(0,0,12,12);quick.Children.Add(b);}
 timer.Interval=TimeSpan.FromSeconds(1);timer.Tick+=(_,_)=>{var c=manager.Counts;stats[0].Text=c.Movies.ToString();stats[1].Text=c.TV.ToString();stats[2].Text=c.Collections.ToString();};timer.Start();Closed+=(_,_)=>{timer.Stop();manager.Dispose();};Page("Dashboard");
 Loaded+=async (_,_)=>await CheckUpdates(false);
 Closing+=(_,e)=>{if(allowClose)return;if(installing||manager.IsBusy){e.Cancel=true;return;}if(updater.Available=="")return;var choice=W.MessageBox.Show("Install "+updater.Available+" and restart? Yes: install. No: exit. Cancel: keep working.","Update available",W.MessageBoxButton.YesNoCancel);if(choice==W.MessageBoxResult.No)return;e.Cancel=true;if(choice==W.MessageBoxResult.Yes)_ = InstallUpdate();};
 }
}
