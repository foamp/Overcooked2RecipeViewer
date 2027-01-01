using System;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;
using System.Runtime.Loader;
using System.Reflection;
internal static class EntryPoint {
 static void Main(string[] args){
  if(args.Length<2)throw new ArgumentException("Usage: Tests <source root> <local game directory> [--smoke]");
  Load(Path.GetFullPath(args[1]));
  try{
   var run=Assembly.GetExecutingAssembly().GetType("Program",true).GetMethod("Run",BindingFlags.Static|BindingFlags.NonPublic);
   run.Invoke(null,new object[]{args});
  }catch(TargetInvocationException e){throw e.InnerException??e;}
 }
 private static void Load(string game){
  string managed=Path.Combine(game,"Overcooked2_Data","Managed");
  AssemblyLoadContext.Default.Resolving+=(context,name)=>{
   var path=Path.Combine(managed,name.Name+".dll");
   if(name.Name=="Assembly-CSharp"){
    // Offline test only: Animator.StringToHash needs Unity's native engine.
    // Skip just the warning animation ID initializer in an in-memory test copy.
    using var resolver=new DefaultAssemblyResolver();
    resolver.AddSearchDirectory(managed);
    using var module=ModuleDefinition.ReadModule(path,new ReaderParameters{AssemblyResolver=resolver});
    var init=module.GetType("RecipeWidgetUIController").Methods.Single(m=>m.Name==".cctor").Body;
    if(init.Instructions.Count!=4||init.Instructions[1].Operand is not MethodReference mr||mr.FullName!="System.Int32 UnityEngine.Animator::StringToHash(System.String)")throw new Exception("Unexpected widget initializer");
    init.Instructions.Clear();
    init.Instructions.Add(Instruction.Create(OpCodes.Ret));
    using var stream=new MemoryStream();
    module.Write(stream);
    stream.Position=0;
    return context.LoadFromStream(stream);
   }
   return File.Exists(path)?context.LoadFromAssemblyPath(path):null;
  };
 }
}
