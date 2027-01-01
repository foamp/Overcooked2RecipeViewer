using System;
using HarmonyLib;
using UnityEngine;

namespace RecipeViewerNext {
 public sealed partial class Viewer {
  readonly PointerGate gate=new PointerGate();
  bool BlockGameInput(){
   if(!isActiveAndEnabled)return false;
   return gate.Block(visible,Input.GetMouseButton(0)||Input.GetMouseButton(1)||Input.GetMouseButton(2),Time.frameCount);
  }
  // Event.Use only reaches IMGUI. T17 also processes submit, click and scroll
  // through its own EventSystem. Do not disable components or reset global input.
  static bool AllowGameInput(){
   var instance=Instance;
   return instance==null||!instance.BlockGameInput();
  }
  void InstallInputGate(){
   foreach(string name in new[]{"T17StandaloneInputModule","InControl.InControlInputModule","UnityEngine.EventSystems.StandaloneInputModule",
                                "InControl.MouseBindingSource","InControl.UnityMouseButtonSource","InControl.UnityMouseAxisSource"}){
    try{
     Type type=name.StartsWith("UnityEngine.")?typeof(UnityEngine.EventSystems.StandaloneInputModule):typeof(T17StandaloneInputModule).Assembly.GetType(name,true);
     var methods=name.EndsWith("Module")?new[]{"Process"}:new[]{"GetState","GetValue"};
     foreach(string method in methods){
      var target=AccessTools.DeclaredMethod(type,method);
      if(target==null){if(method=="GetState"&&name.EndsWith("AxisSource"))continue;throw new MissingMethodException(name,method);}
      harmony.Patch(target,new HarmonyMethod(AccessTools.Method(typeof(Viewer),"AllowGameInput")));
     }
    }catch(Exception ex){Logger.LogWarning("输入隔离未完整加载 "+name+" "+ex.Message);}
   }
  }
  void OnApplicationFocus(bool focus){if(!focus)CancelDrag();}
  void OnDisable(){CancelDrag();gate.Reset();}
 }
}
