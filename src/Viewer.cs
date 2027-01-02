using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using OrderController;
using GameModes.Horde;
using Team17.Online;
using Team17.Online.Multiplayer.Messaging;
using OC2CustomOrderMod.Discovery;
namespace RecipeViewerNext {
 [BepInPlugin(Guid, "Overcooked2RecipeViewer", "1.6.5")]
 public sealed partial class Viewer : BaseUnityPlugin {
  public const string Guid="io.github.overcooked2.recipepreview";
  internal static Viewer Instance; private static LocalAssets localAssets; private bool initialized;
  private Harmony harmony; private Catalog catalog; private Art art;
  private HistoryStore store; private Match current; private Level live;
  private ClientKitchenFlowControllerBase flow;
  private ClientHordeFlowController hordeFlow;
  private RoundData round; private int phase=-1; private float startedAt,nextSave,nextCheck;
  private bool dirty, visible, recordEnabled=true;
  private string capturedScene=""; private LevelConfigBase capturedConfig;
  private readonly Dictionary<ClientOrderControllerBase,int> teamMap=new Dictionary<ClientOrderControllerBase,int>();
  private ConfigEntry<KeyboardShortcut> key; private ConfigEntry<float> uiScale;
  private ConfigEntry<bool> record; private ConfigEntry<bool> follow,hideCatalog,ticketPng,orderCards;private ConfigEntry<int> densitySetting,cardPercent;
  private ConfigEntry<string> favorites,modernTheme;private ConfigEntry<float> modernOpacity;
  internal readonly Dictionary<string,OrderDefinitionNode> Nodes=new Dictionary<string,OrderDefinitionNode>(StringComparer.Ordinal);
  private void Awake(){if(!CurrentAssetCache()||!TryInitializeAssets())BeginAssetPreparation();}
  private bool TryInitializeAssets(){
   try{localAssets=new LocalAssets(Path.Combine(Paths.ConfigPath,LocalAssets.FolderName));localAssets.Validate();catalog=Catalog.Read(ResourceText("rv.catalog.json"));art=new Art(ResourceText("rv.index.json"));foreach(var l in catalog.Levels)foreach(var ph in l.Phases)foreach(var r in ph.Recipes)r.Name=art.Name(r);}
   catch(Exception e){Logger.LogWarning("RecipeViewer local data: "+e.Message);return false;}
   InitializeViewer();return true;
  }
  private void InitializeViewer(){
   Instance=this;initialized=true;
   key=Config.Bind("Keyboard shortcuts","Toggle all recipe images",new KeyboardShortcut(KeyCode.Insert),"打开 / 关闭菜谱工作台");
   uiScale=Config.Bind("Interface","Scale",Design.DefaultScale,"界面缩放 0.5–2.0");modernTheme=Config.Bind("新界面","主题","Cream","Cream / Kitchen / Ocean / Charcoal");modernOpacity=Config.Bind("新界面","遮罩透明度",0.7f,"0.0–1.0");
   record=Config.Bind("对局历史","启用本地记录",true,"仅记录菜谱出现顺序与关卡，不记录玩家身份");
   follow=Config.Bind("Interface","自动跟随当前关卡",true,"打开时优先查看当前实际菜谱");
   orderCards=Config.Bind("新界面","屏幕原版订单",false,"菜谱和历史图卡使用原版订单样式，独立于 PNG 导出");
   ticketPng=Config.Bind("新界面","原版订单PNG",true,"PNG 使用游戏订单布局，关闭可导出含菜名和价格的详细图卡");
   cardPercent=Config.Bind("新界面","卡片大小",Design.DefaultCardPercent,"菜谱和历史图卡大小 60–100%，独立于界面缩放");
   hideCatalog=Config.Bind("新界面","折叠关卡栏",false,"隐藏关卡目录扩大菜谱显示");densitySetting=Config.Bind("新界面","图卡密度",0,"0紧凑 / 1舒适 / 2大图");favorites=Config.Bind("Interface","收藏关卡","","收藏的关卡键");
   try{store=new HistoryStore(Path.Combine(Paths.ConfigPath,"Overcooked2RecipeViewer-history"));}catch(Exception e){Logger.LogError("历史目录不可用 "+e.Message);}
   try{sorter=new RecipeSort(Path.Combine(Paths.ConfigPath,"Overcooked2RecipeViewer-sort.json"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Overcooked2RecipePreview/layouts.txt"));}catch(Exception e){Logger.LogWarning("排序文件无法读取，未覆盖原文件："+e.Message);} try{rowStore=new RowStore(Path.Combine(Paths.ConfigPath,"Overcooked2RecipeViewer-rows.json"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Overcooked2RecipePreview/layouts.txt"));}catch(Exception e){Logger.LogWarning("分行文件不可用："+e.Message);} harmony=new Harmony(Guid);
   InitExport();
   InstallInputGate();
   Patch(typeof(PlayerLobbyFlowroutine),"LoadKitchen",typeof(Patches),"LobbyPrefix",null,4);
   Patch(typeof(LoadingScreenFlow),"LoadScene",typeof(Patches),"LoadingPrefix",null,2);
   Patch(typeof(ClientKitchenFlowControllerBase),"StartSynchronising",typeof(Patches),"StartPrefix","StartPostfix",1);
   Patch(typeof(ClientHordeFlowController),"StartSynchronising",typeof(Patches),null,"HordeStartPostfix",1);
   Patch(typeof(ClientOrderControllerBase),"AddNewOrder",typeof(Patches),null,"OrderPostfix",1);
   Patch(typeof(DynamicRoundData),"MoveToNextPhase",typeof(Patches),null,"PhasePostfix",1);
   SceneManager.activeSceneChanged+=SceneChanged;
   try{var cfg=GameConfig();if(cfg!=null)CaptureLive(cfg,SceneName());}catch(Exception e){Logger.LogDebug("Initial current level capture: "+e.Message);}
   Logger.LogInfo("RecipeViewer 1.6.5 loaded, catalog "+catalog.Levels.Count+"; read-only order observer.");
   if(art.MissingCount>0)Logger.LogWarning("RecipeViewer: "+art.MissingCount+" local recipe cards unavailable; all recipe names retained. See Overcooked2RecipeViewer-assets.log in config.");
  }
  private void Patch(Type target,string method,Type owner,string pre,string post,int argc){
   try{
    MethodInfo m=null;
    foreach(var c in target.GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance|BindingFlags.DeclaredOnly)){
      if(c.Name!=method||c.GetParameters().Length!=argc)continue;
      if(method=="LoadScene"&&c.GetParameters()[0].ParameterType!=typeof(string))continue;
      if(method=="LoadKitchen"&&c.GetParameters()[0].ParameterType!=typeof(int))continue;
      if(m!=null)throw new Exception("ambiguous signature");m=c;
    }
    if(m==null)throw new MissingMethodException(target.FullName,method);
    harmony.Patch(m,pre==null?null:new HarmonyMethod(AccessTools.Method(owner,pre)),post==null?null:new HarmonyMethod(AccessTools.Method(owner,post)));
   }catch(Exception e){Logger.LogWarning("无法绑定 "+target.Name+"."+method+"："+e.Message);}
  }
  internal static string ResourceText(string name){return localAssets.Text(name);}
  internal static byte[] ResourceBytes(string name){return localAssets.Read(name);}
  private static LevelConfigBase GameConfig(){try{return GameUtils.GetLevelConfig();}catch{return null;}}
  private static string SceneName(){try{var s=GameUtils.GetGameSession();if(s!=null&&s.LevelSettings!=null&&s.LevelSettings.SceneDirectoryVarientEntry!=null){var n=s.LevelSettings.SceneDirectoryVarientEntry.SceneName;if(!string.IsNullOrEmpty(n))return n;}}catch{}return SceneManager.GetActiveScene().name;}
  private static int Players(){try{if(ClientUserSystem.m_Users!=null&&ClientUserSystem.m_Users.Count>=1&&ClientUserSystem.m_Users.Count<=4)return ClientUserSystem.m_Users.Count;if(ServerUserSystem.m_Users!=null&&ServerUserSystem.m_Users.Count>=1&&ServerUserSystem.m_Users.Count<=4)return ServerUserSystem.m_Users.Count;}catch{}return -1;}
  internal Recipe MakeRecipe(OrderDefinitionNode node,int score=-1){
   if(node==null)return null;var r=new Recipe{Uid=node.m_uID,Raw=node.name??"",Name=RecipeNameFormatter.FormatDisplayName(node.name),Score=score};
   Recipe known;if(catalog.Recipes.TryGetValue(r.Key,out known)){r.Name=known.Name;}
   Nodes[r.Key]=node;return r;
  }
  private void AddEntries(Phase p,RecipeList.Entry[] es){if(es==null)return;foreach(var e in es){if(e==null||e.m_order==null)continue;AddUnique(p,MakeRecipe(e.m_order,e.m_scoreForMeal));}}
  private static void AddUnique(Phase p,Recipe r){if(r==null)return;foreach(var x in p.Recipes)if(x.Key==r.Key)return;p.Recipes.Add(r);}
  private void AddRound(Level l,RoundData data){
   if(data==null)return;var dy=data as DynamicRoundData;
   if(dy!=null&&dy.Phases!=null&&dy.Phases.Length>0){for(int i=0;i<dy.Phases.Length;i++){var p=new Phase{Index=i,Name="阶段 "+(i+1)};if(dy.Phases[i]!=null&&dy.Phases[i].Recipes!=null)AddEntries(p,dy.Phases[i].Recipes.m_recipes);if(p.Recipes.Count>0)l.Phases.Add(p);}}
   else{var p=new Phase{Index=l.Phases.Count,Name=l.Phases.Count==0?"主阶段":"变体 "+(l.Phases.Count+1)};if(data.m_recipes!=null)AddEntries(p,data.m_recipes.m_recipes);var sc=data as ScriptedRoundData;if(sc!=null)AddEntries(p,sc.m_manualOrder);if(p.Recipes.Count>0)l.Phases.Add(p);}
  }
  private void CaptureLive(LevelConfigBase cfg,string scene){
   if(cfg==null)return;Nodes.Clear();ClearOrderCache();var known=catalog.UniqueScene(scene);var l=new Level{Key=known!=null?known.Key:"live_"+scene+"_"+cfg.name,Name=known!=null?known.Name:(cfg.name??scene),Group=known!=null?known.Group:"当前关卡",Scene=scene,Live=true,LegacyKey=cfg.GetType().FullName+"|"+cfg.name};
   var horde=cfg as HordeLevelConfig;
   if(horde!=null){
    l.IsHorde=true;round=null;
    for(int i=0;i<horde.m_waves.Count;i++){var wave=horde.m_waves[i];var p=new Phase{Index=i,Name="第 "+(i+1)+" 波"};
     if(wave.m_recipes!=null&&wave.m_recipes.m_recipes!=null)foreach(var e in wave.m_recipes.m_recipes){if(e==null||e.m_order==null)continue;int money=-1;try{if(horde.m_recipeMoney!=null)money=horde.m_recipeMoney.Get(e.m_order);}catch{}AddUnique(p,MakeRecipe(e.m_order,money));}
     if(p.Recipes.Count>0)l.Phases.Add(p);
    }
   }else{
   try{var k=cfg as KitchenLevelConfigBase;round=k==null?null:k.GetRoundData();AddRound(l,round);}catch(Exception e){Logger.LogDebug("round scan "+e.Message);}
   try{var p=new Phase{Index=-2,Name="其他可用菜谱"};var all=cfg.GetAllRecipes();if(all!=null)foreach(var n in all){var r=MakeRecipe(n);if(r!=null&&!l.All().Exists(x=>x.Key==r.Key))AddUnique(p,r);}var single=cfg as SinglePlayerLevelConfig;if(single!=null)AddEntries(p,single.RecipeOrder);if(p.Recipes.Count>0)l.Phases.Add(p);}catch(Exception e){Logger.LogDebug("recipe fallback "+e.Message);}
   }
   if(l.Phases.Count>0){if(tab==0&&(live==null||live.IsHorde!=l.IsHorde||live.Key!=l.Key))selectedPhase=-1;live=l;if(follow!=null&&follow.Value&&visible){tab=0;selected=l;selectedPhase=-1;gridScroll=Vector2.zero;}}
  }
  private void ResetLive(){
   live=null;round=null;Nodes.Clear();ClearOrderCache();
   if(tab==0||(selected!=null&&selected.Live)){selected=null;selectedPhase=-1;orderScope="";gridScroll=Vector2.zero;CancelDrag();}
  }
  internal void HordeStarted(ClientHordeFlowController f){
   if(f==null)return;Finish("重新开始 / 开局");hordeFlow=f;ResetLive();
   var cfg=(f.GetLevelConfig()??GameConfig()??capturedConfig) as HordeLevelConfig;if(cfg!=null)CaptureLive(cfg,SceneName());
  }
  internal void Pending(string scene,LevelConfigBase config){if(!string.IsNullOrEmpty(scene))capturedScene=scene;if(config!=null)capturedConfig=config;}
  internal void Loading(string scene){Finish("离开 / 切换关卡");ResetLive();if(capturedScene!=scene)capturedConfig=null;capturedScene=scene??"";}
  internal void Start(ClientKitchenFlowControllerBase f){
   if(f==null)return;Finish("重新开局 / 结束");flow=f;hordeFlow=null;ResetLive();teamMap.Clear();phase=-1;startedAt=Time.realtimeSinceStartup;nextSave=startedAt+2;
   string scene=SceneName();if(string.IsNullOrEmpty(scene))scene=capturedScene;
   var cfg=GameConfig()??capturedConfig;try{CaptureLive(cfg,scene);}catch{}
   if(round!=null&&!(round is DynamicRoundData))phase=0;
   var known=catalog.UniqueScene(scene);current=HistoryStore.New(scene,live!=null?live.Key:(known!=null?known.Key:""),live!=null?live.Name:(known!=null?known.Name:scene),Players());
   recordEnabled=record.Value;dirty=false;
  }
  internal void Started(ClientKitchenFlowControllerBase f){if(flow!=f)return;try{var cfg=GameConfig();if(cfg!=null&&live==null)CaptureLive(cfg,SceneName());if(current!=null&&live!=null){current.Name=live.Name;current.LevelKey=live.Key;}if(round!=null&&!(round is DynamicRoundData))phase=0;}catch{}}
  internal void PhaseChanged(DynamicRoundData data,RoundInstanceDataBase d){if(current==null||data==null||d==null||round!=data)return;try{var f=AccessTools.Field(d.GetType(),"CurrentPhase");if(f!=null)phase=(int)f.GetValue(d);}catch{}}
  private int Team(ClientOrderControllerBase controller){
   int team;if(teamMap.TryGetValue(controller,out team))return team;
   try{foreach(TeamID t in new[]{TeamID.One,TeamID.Two}){var monitor=flow.GetMonitorForTeam(t);if(monitor!=null&&object.ReferenceEquals(monitor.OrdersController,controller)){team=Convert.ToInt32(t)+1;teamMap[controller]=team;return team;}}}catch{}
   team=-(teamMap.Count+1);teamMap[controller]=team;return team;
  }
  internal void AddOrder(ClientOrderControllerBase controller,Serialisable data){
   if(!recordEnabled||record==null||!record.Value||current==null||flow==null||controller==null)return;
   var o=data as ServerOrderData;if(o==null||o.RecipeListEntry==null||o.RecipeListEntry.m_order==null)return;
   var r=MakeRecipe(o.RecipeListEntry.m_order,o.RecipeListEntry.m_scoreForMeal);int team=Team(controller);
   if(current.Add(r,o.ID.m_id,team,phase,Time.realtimeSinceStartup-startedAt)){dirty=true;if(current.Players<1)current.Players=Players();}
  }
  private void Save(){if(store==null||current==null||!dirty)return;try{store.Save(current);dirty=false;}catch(Exception e){Logger.LogWarning("历史保存失败："+e.Message);}}
  private void Finish(string why){if(current!=null){current.Ended=HistoryStore.Now();current.Reason=why;dirty=true;Save();current=null;historyLoaded=false;}flow=null;hordeFlow=null;teamMap.Clear();}
  private void SceneChanged(Scene oldScene,Scene newScene){if(current!=null)Finish("离开 / 切换关卡");hordeFlow=null;ResetLive();}
  private void Update(){
   if(!initialized){PollAssetPreparation();return;}
   PumpExport();
   if(key!=null&&key.Value.IsDown()&&exportOpen){CloseExport();}
   else if(key!=null&&key.Value.IsDown()){CancelDrag();visible=!visible;if(visible){PrepareUi();if(follow.Value){tab=0;selected=live;selectedPhase=-1;gridScroll=Vector2.zero;}else if(tab==0&&live!=null&&live.IsHorde){selectedPhase=-1;gridScroll=Vector2.zero;}historyLoaded=false;} }
   if(visible&&Input.GetKeyDown(KeyCode.Escape)){if(exportOpen)CloseExport();else if(grabRow>=0)CancelDrag();else if(ToolbarToolsOpen)CloseToolbarTools();else visible=false;}
   BlockGameInput();
   if(Time.realtimeSinceStartup>=nextCheck){nextCheck=Time.realtimeSinceStartup+1;if(current!=null&&flow==null)Finish("退出 / 中断");if((flow!=null||hordeFlow!=null)&&live==null){try{var cfg=hordeFlow!=null?hordeFlow.GetLevelConfig():GameConfig();if(hordeFlow!=null&&!(cfg is HordeLevelConfig))cfg=null;if(cfg!=null){CaptureLive(cfg,SceneName());if(current!=null&&live!=null){current.Name=live.Name;current.LevelKey=live.Key;dirty=true;}}}catch{}}if(current!=null&&recordEnabled&&!record.Value){recordEnabled=false;Finish("记录已关闭");}}
   if(Time.realtimeSinceStartup>=nextSave){nextSave=Time.realtimeSinceStartup+2;Save();}
  }
  private void OnApplicationQuit(){Finish("游戏退出");}
  private void OnDestroy(){DisposeAssetPreparation();if(!initialized)return;CloseExport(true);CancelDrag();DisposeOrderLayout();Finish("查看器停止");SceneManager.activeSceneChanged-=SceneChanged;if(harmony!=null)harmony.UnpatchSelf();if(art!=null)art.Dispose();DestroyUi();Instance=null;}
 }
 internal static class Patches{
  private static void Safe(Action<Viewer> a){try{var v=Viewer.Instance;if(v!=null)a(v);}catch(Exception){}}
  internal static void LobbyPrefix(object[] __args){Safe(v=>{string scene=__args[1] as string;var s=__args[3] as GameSession.GameLevelSettings;v.Pending(scene,s!=null&&s.SceneDirectoryVarientEntry!=null?s.SceneDirectoryVarientEntry.LevelConfig:null);});}
  internal static void LoadingPrefix(object[] __args){Safe(v=>v.Loading(__args[0] as string));}
  internal static void StartPrefix(ClientKitchenFlowControllerBase __instance){Safe(v=>v.Start(__instance));}
  internal static void StartPostfix(ClientKitchenFlowControllerBase __instance){Safe(v=>v.Started(__instance));}
  internal static void HordeStartPostfix(ClientHordeFlowController __instance){Safe(v=>v.HordeStarted(__instance));}
  [HarmonyPriority(Priority.Last)]
  internal static void OrderPostfix(ClientOrderControllerBase __instance,Serialisable _data){Safe(v=>v.AddOrder(__instance,_data));}
  internal static void PhasePostfix(DynamicRoundData __instance,RoundInstanceDataBase _data){Safe(v=>v.PhaseChanged(__instance,_data));}
 }
}
