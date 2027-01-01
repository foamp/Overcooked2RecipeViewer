using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Globalization;
using System.Text;
using System.Threading;
namespace RecipeViewerNext.Extraction {
 public static class ManagedAssetCache {
  const string Stamp="recipe-cache-v2.txt";
  static string Fingerprint(string game){
   string root=Path.GetFullPath(game).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
   string stream=Path.Combine(Path.Combine(Path.Combine(root,"Overcooked2_Data"),"StreamingAssets"),"Windows"),diy=Path.Combine(Path.Combine(Path.Combine(root,"BepInEx"),"plugins"),"OC2DIYLevel");
   var all=new List<string>(X.Files(stream,"*"));all.AddRange(X.Files(diy,"common*"));foreach(var dir in X.Dirs(Path.Combine(diy,"levels")))all.AddRange(X.Files(dir,"*"));
   if(all.Count==0)throw new IOException("No local game bundles found.");
   var b=new StringBuilder("recipe-cache-v2-managed\n");foreach(var p in all.OrderBy(x=>x,StringComparer.OrdinalIgnoreCase)){var fi=new FileInfo(p);b.Append(p.Substring(root.Length).Replace('\\','/').ToLowerInvariant()).Append('|').Append(fi.Length.ToString(CultureInfo.InvariantCulture)).Append('|').Append(fi.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture)).Append('\n');}
   using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(b.ToString()))).Replace("-","");
  }
  public static bool Current(string game,string root){try{string path=Path.Combine(root,Stamp);return File.Exists(path)&&File.ReadAllText(path).Trim()==Fingerprint(game);}catch{return false;}}
  static FileStream Acquire(string path){
   DateTime deadline=DateTime.UtcNow.AddMinutes(30);
   while(true){try{return new FileStream(path,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}catch(IOException){if(DateTime.UtcNow>=deadline)throw;Thread.Sleep(250);}}
  }
  public static void Prepare(string game,string root,Action<string> progress){
   if(progress==null)progress=delegate{};game=Path.GetFullPath(game);root=Path.GetFullPath(root);string parent=Path.GetDirectoryName(root);
   if(Path.GetFileName(root)!=LocalAssets.FolderName||!Directory.Exists(game)||!File.Exists(Path.Combine(Path.Combine(Path.Combine(game,"Overcooked2_Data"),"Managed"),"Assembly-CSharp.dll")))throw new IOException("Invalid local game or cache directory.");
   Directory.CreateDirectory(parent);
   using(Acquire(root+".managed.lock")){
    if(Current(game,root)){try{new LocalAssets(root).Validate();progress("Cache already verified");return;}catch{}}
    string stamp=Fingerprint(game),token=Guid.NewGuid().ToString("N"),stage=root+".stage-"+token,backup=root+".backup-"+token;Directory.CreateDirectory(stage);
    using(var log=new StreamWriter(root+".log",false,new UTF8Encoding(false))){
     Action<string> report=s=>{log.WriteLine(DateTime.Now.ToString("HH:mm:ss",CultureInfo.InvariantCulture)+" "+s);log.Flush();progress(s);};
     try{
      report("Reading local Unity assets");var db=new AssetDatabase();var catalog=new CatalogExtractor(game,db);var metadata=catalog.Read(report);X.Save(Path.Combine(stage,"catalog.json"),metadata);
      var cards=new CardExtractor(game,Path.Combine(stage,"cards"),catalog,metadata);cards.Write(report);new LocalAssets(stage).Validate();
      if(Fingerprint(game)!=stamp)throw new IOException("Game resource files changed during preparation. Retry after update.");
      File.WriteAllText(Path.Combine(stage,Stamp),stamp,new UTF8Encoding(false));bool old=false;
      try{if(Directory.Exists(root)){if((File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0)throw new IOException("Refusing redirected cache directory.");Directory.Move(root,backup);old=true;}Directory.Move(stage,root);}
      catch{if(old&&!Directory.Exists(root))Directory.Move(backup,root);throw;}
      report("Local recipe resources ready");
     }catch(Exception e){log.WriteLine(e.ToString());log.Flush();throw;}
     finally{
      // The stage is created exclusively for this operation, never a user directory.
      try{if(Directory.Exists(stage)&&Path.GetDirectoryName(Path.GetFullPath(stage))==parent&&Path.GetFileName(stage)==LocalAssets.FolderName+".stage-"+token&&(File.GetAttributes(stage)&FileAttributes.ReparsePoint)==0)Directory.Delete(stage,true);}catch(IOException){}catch(UnauthorizedAccessException){}
     }
    }
   }
  }
 }
}
