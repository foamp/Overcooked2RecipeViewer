"""Synthetic Horde test assets; reuse parser-conformant UnityFS writer.
The complex stress fixtures produced by the imported generator are harmless
additional test maps; no official assets are copied or embedded.
"""
import pathlib,sys
source=pathlib.Path(__file__).resolve().parents[1]/'complex-stress'/'generate.py'
exec(compile(source.read_text(encoding='utf-8-sig'),str(source),'exec'),globals())
# Additional independent Horde type trees match the installed LevelEditorStub.dll.
hd=d.parent/'horde';hd.mkdir(exist_ok=True)
hlevel=typ(114,[S('levelNameZH'),S('levelName'),S('sceneName'),I('levelType'),A('recipes'),P('config_1p'),P('config_2p'),P('config_3p'),P('config_4p')])
hplayer=typ(114,[P('hordeLevelConfig')])
hconfig=typ(114,[A('hordeWaveDataSOs')])
hwd=typ(114,[P('recipeListSO')])
hlist=typ(114,[A('recipes')])
objects=[]
for j in range(1,9):
 tx(j,'horde_test_icon_%02d'%j,((29+j*23)%255,(255-j*20)%255,(j*33)%255,255))
 add(100+j,ingredient,st('horde_ingredient_%02d'%j)+ptr(j))
 name='HordeSynthetic'+str(j)
 raw=st(name)+i(2200100+j)+st(name)+i(60+10*j)+i(1)+ptr(j)+ptr(0)+ptr(0)+ptr(0)+ptr(0)+arr([100+j])+arr([])
 add(200+j,recipe,raw)
pools=[[[1,2],[3],[4]],[[1],[3,5],[4,6]],[[2],[5],[6]],[[1,2],[3,4],[5,6],[7]]]
for p,waves in enumerate(pools):
 waveids=[]
 for n,recipes in enumerate(waves):
  li=1000+p*100+n*2;wid=li+1
  add(li,hlist,arr([200+j for j in recipes]));add(wid,hwd,ptr(li));waveids.append(wid)
 add(2000+p,hconfig,arr(waveids));add(2010+p,hplayer,ptr(2000+p))
# Flat recipe list omits six mandatory wave recipes and includes a decoy not present in ANY wave.
add(3000,hlevel,st('合成敌群关')+st('Synthetic Horde')+st('scene_test_horde')+i(2)+arr([201,208])+b''.join(ptr(2010+p) for p in range(4)))
(hd/'info_horde').write_bytes(unity_bundle(type_defs,objects,'synthetic-horde.assets'))
(hd/'scene_test_horde').write_bytes(b'synthetic marker only; not playable')
print('Synthetic Horde 4 players, per-player wave counts',list(map(len,pools)),'actual wave union recipes=7; flat-only decoy=8')

