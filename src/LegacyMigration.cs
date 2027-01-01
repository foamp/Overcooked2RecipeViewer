using System;
using System.IO;
namespace RecipeViewerNext {
 public static class LegacyMigration{
  public static bool CopyOnce(string source,string dest){if(File.Exists(dest)||!File.Exists(source))return false;Directory.CreateDirectory(Path.GetDirectoryName(dest));string temp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.Copy(source,temp,false);try{File.Move(temp,dest);return true;}catch(IOException){if(File.Exists(dest))return false;throw;}}finally{if(File.Exists(temp))File.Delete(temp);}}
 }
}
