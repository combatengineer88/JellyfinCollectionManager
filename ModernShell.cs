using W = System.Windows;
using C = System.Windows.Controls;
using M = System.Windows.Media;
using System.Windows.Forms.Integration;

// Transitional WPF shell: retains the tested WinForms collection workspace.
internal sealed class ModernShell : W.Window {
 readonly Manager manager = new();
 readonly W.Threading.DispatcherTimer timer = new();
 readonly C.TextBlock[] stats = new C.TextBlock[3];
 static M.SolidColorBrush Brush(string hex) => new((M.Color)M.ColorConverter.ConvertFromString(hex));
 public ModernShell(){
 Title="Jellyfin Collection Manager 1.7.0 Preview"; Width=1450; Height=900; MinWidth=1000; MinHeight=650; WindowState=W.WindowState.Maximized;
 Background=Brush("#111C29"); Foreground=Brush("#E7F0F9"); FontFamily=new M.FontFamily("Segoe UI");
 var root=new C.DockPanel(); Content=root;
 var top=new C.StackPanel{Margin=new W.Thickness(20,12,20,12)}; C.DockPanel.SetDock(top,C.Dock.Top);root.Children.Add(top);
 top.Children.Add(new C.TextBlock{Text="JELLYFIN  /  COLLECTION MANAGER",FontSize=24,FontWeight=W.FontWeights.SemiBold});
 top.Children.Add(new C.TextBlock{Text="WPF preview  •  Classic workspace retained",Foreground=Brush("#68C7ED"),Margin=new W.Thickness(0,4,0,10)});
 var grid=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};top.Children.Add(grid);
 string[] labels={"MOVIES","TV SHOWS","COLLECTIONS"};
 for(int i=0;i<3;i++){var panel=new C.StackPanel();panel.Children.Add(new C.TextBlock{Text=labels[i],Foreground=Brush("#9BB5C9"),FontSize=12});stats[i]=new C.TextBlock{Text="0",FontSize=30,FontWeight=W.FontWeights.Bold};panel.Children.Add(stats[i]);grid.Children.Add(new C.Border{Background=Brush("#223448"),CornerRadius=new W.CornerRadius(12),Padding=new W.Thickness(16),Margin=new W.Thickness(0,0,10,0),Child=panel});}
 var nav=new C.StackPanel{Width=190,Margin=new W.Thickness(12)};C.DockPanel.SetDock(nav,C.Dock.Left);root.Children.Add(nav);
 foreach(var page in new[]{"Scan library","Suggested collections","Existing collections","Artwork Manager","Member artwork","Export library"}){var b=new C.Button{Content=page,Margin=new W.Thickness(0,0,0,8),Padding=new W.Thickness(10),Background=Brush("#223448"),Foreground=Brush("#E7F0F9"),BorderBrush=Brush("#36516B"),HorizontalContentAlignment=W.HorizontalAlignment.Left};b.Click+=(_,_)=>manager.Navigate(page);nav.Children.Add(b);}
 var host=new WindowsFormsHost(); var panelHost=new System.Windows.Forms.Panel{Dock=System.Windows.Forms.DockStyle.Fill};manager.TopLevel=false;manager.FormBorderStyle=System.Windows.Forms.FormBorderStyle.None;manager.WindowState=System.Windows.Forms.FormWindowState.Normal;manager.Dock=System.Windows.Forms.DockStyle.Fill;panelHost.Controls.Add(manager);host.Child=panelHost;root.Children.Add(host);manager.Show();
 timer.Interval=TimeSpan.FromSeconds(1);timer.Tick+=(_,_)=>{var c=manager.Counts;stats[0].Text=c.Movies.ToString();stats[1].Text=c.TV.ToString();stats[2].Text=c.Collections.ToString();};timer.Start();Closed+=(_,_)=>{timer.Stop();manager.Dispose();};
 }
}
