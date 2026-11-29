using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;

namespace Biandan {
 internal sealed class WindowsRelease {
  internal const string RepositoryUrl="https://github.com/ShiShiBits1/biandan-windows";
  const string LatestApi="https://api.github.com/repos/ShiShiBits1/biandan-windows/releases/latest";
  internal static readonly Version Installed=Version.Parse(typeof(App).Assembly.GetName().Version.ToString(3));
  internal Version Number{get;private set;}
  internal string Tag{get{return "v"+Number.ToString(3);}}
  internal string PageUrl{get{return RepositoryUrl+"/releases/tag/"+Tag;}}
  internal string PackageUrl{get{return RepositoryUrl+"/releases/download/"+Tag+"/"+PackageName;}}
  string PackageName{get{return "Biandan-Windows-x64-"+Number.ToString(3)+".zip";}}

  internal static WindowsRelease NewerTag(string tag,Version installed){
   Version number;
   if(string.IsNullOrEmpty(tag)||tag[0]!='v'||!Version.TryParse(tag.Substring(1),out number)||
      number.Build<0||number.Revision>=0||"v"+number.ToString(3)!=tag||number<=installed)return null;
   return new WindowsRelease{Number=number};
  }

  internal static WindowsRelease FromResponse(Dictionary<string,object> data,Version installed){
   if(data==null||data.B("draft")||data.B("prerelease"))return null;
   var release=NewerTag(data.S("tag_name"),installed);
   if(release==null)return null;
   foreach(var asset in data.Rows("assets")){
    if(asset.S("name")==release.PackageName&&asset.S("state")=="uploaded"&&asset.S("browser_download_url")==release.PackageUrl&&
       asset.I("size")>0)return release;
   }
   return null;
  }

  internal static async Task<WindowsRelease> CheckAsync(){
   using(var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false})){
    client.Timeout=TimeSpan.FromSeconds(15);
    client.MaxResponseContentBufferSize=1024*1024;
    client.DefaultRequestHeaders.UserAgent.ParseAdd("Biandan-Windows/"+Installed.ToString(3));
    client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
    using(var response=await client.GetAsync(LatestApi)){
     if(response.StatusCode==HttpStatusCode.NotFound)return null;
     response.EnsureSuccessStatusCode();
     return FromResponse(J.Parse(await response.Content.ReadAsStringAsync()),Installed);
    }
   }
  }
 }
}
