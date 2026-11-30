using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using W = System.Windows;

internal sealed class Updater {
 const string Repo="combatengineer88/JellyfinCollectionManager";
 const string Asset="JellyfinCollectionManager.exe";
 readonly HttpClient http=new(){Timeout=TimeSpan.FromMinutes(5)};
 string? download, checksum;
 public string Available {get;private set;}="";
 public string Installed => Assembly.GetExecutingAssembly().GetName().Version!.ToString(3);
 public Updater(){http.DefaultRequestHeaders.UserAgent.ParseAdd("JellyfinCollectionManager/"+Installed);}
 public async Task<bool> Check(){
 download=null;checksum=null;Available="";
 using var response=await http.GetAsync("https://api.github.com/repos/"+Repo+"/releases/latest");
 if(response.StatusCode==System.Net.HttpStatusCode.NotFound)return false;
 response.EnsureSuccessStatusCode();
 using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync());
 var root=json.RootElement; var tag=root.GetProperty("tag_name").GetString()??"";
 download=null;checksum=null;Available="";
 if(!Version.TryParse(tag.TrimStart('v'),out var version)||version<=Version.Parse(Installed))return false;
 foreach(var a in root.GetProperty("assets").EnumerateArray()){
 var name=a.GetProperty("name").GetString();var url=a.GetProperty("browser_download_url").GetString();
 if(name==Asset)download=url;if(name==Asset+".sha256")checksum=url;
 }
 if(download==null||checksum==null)return false;
 if(!download.StartsWith("https://github.com/"+Repo+"/releases/download/",StringComparison.OrdinalIgnoreCase)||!checksum.StartsWith("https://github.com/"+Repo+"/releases/download/",StringComparison.OrdinalIgnoreCase))return false;
 Available=tag;return true;
 }
 public async Task Prepare(){
 if(download==null||checksum==null)throw new InvalidOperationException("No verified release available.");
 var exe=Environment.ProcessPath??throw new InvalidOperationException("Executable path unavailable.");
 if(!exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Installed executable required.");
 var probe=Path.Combine(Path.GetDirectoryName(exe)!,".jcm-write-"+Guid.NewGuid().ToString("N"));using(File.Create(probe)){}File.Delete(probe);
 var dir=Path.Combine(Path.GetTempPath(),"JCM-update-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
 var staged=Path.Combine(dir,Asset);
 var expected=(await http.GetStringAsync(checksum)).Trim().Split(' ', '\t','\r','\n')[0];
 using(var stream=await http.GetStreamAsync(download))using(var file=File.Create(staged))await stream.CopyToAsync(file);
 using(var file=File.OpenRead(staged)){var actual=Convert.ToHexString(await SHA256.HashDataAsync(file));if(!actual.Equals(expected,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Update checksum mismatch.");}
 var script=Path.Combine(dir,"install.ps1");
 File.WriteAllText(script,@"param([int]$oldPid,[string]$target,[string]$staged)
 $ErrorActionPreference='Stop'
 $backup=$target+'.previous'
 $next=$target+'.incoming'
 try {
 $p=Get-Process -Id $oldPid -ErrorAction SilentlyContinue
 if($p){if(-not $p.WaitForExit(60000)){throw 'Application did not close'}}
 Copy-Item -LiteralPath $staged -Destination $next -Force
 [IO.File]::Replace($next,$target,$backup,$true)
 try { $new=Start-Process -FilePath $target -WorkingDirectory (Split-Path -Parent $target) -PassThru -ErrorAction Stop; if($new.WaitForExit(15000) -and $new.ExitCode -ne 0){throw ('Updated application exited with code '+$new.ExitCode)} }
 catch { [IO.File]::Replace($backup,$target,$null,$true); Start-Process -FilePath $target; throw }
 } catch { Add-Content -LiteralPath ($staged+'.log') -Value $_.ToString(); Add-Type -AssemblyName System.Windows.Forms; [System.Windows.Forms.MessageBox]::Show($_.ToString(),'Update failed') }
 ");
 var psi=new ProcessStartInfo("powershell.exe"){UseShellExecute=false,CreateNoWindow=true};
 foreach(var arg in new[]{"-NoProfile","-ExecutionPolicy","Bypass","-File",script,Environment.ProcessId.ToString(),exe,staged})psi.ArgumentList.Add(arg);
 _ = Process.Start(psi)??throw new InvalidOperationException("Could not launch updater.");
 }
}
