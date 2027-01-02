import struct as s, pathlib, sys, json, zlib
base=pathlib.Path(sys.argv[1])
d=base/'GameFixture'/'BepInEx/plugins/OC2DIYLevel/levels/stress'
d.mkdir(parents=True,exist_ok=True)
def i(v):return s.pack('<i',v)
def q(v):return s.pack('<q',v)
def u(v):return s.pack('>I',v)
def w(v):return s.pack('>Q',v)
def c(v):return v.encode()+b'\0'
def align(b):return b+b'\0'*((-len(b))%4)
def st(v):return align(i(len(v.encode()))+v.encode())
def ptr(v):
 if isinstance(v,tuple):return i(v[0])+q(v[1])
 return i(0)+q(v)
def arr(vals):return i(len(vals))+b''.join(ptr(x) for x in vals)
# exact minimal Unity 2017.4.8f1 file grammar accepted by real parser; no copyrighted assets
def N(name,t,size=-1,children=(),flags=0):return(name,t,size,children,flags)
def S(name):return N(name,'#840')
def I(name):return N(name,'int',4)
def P(name):return N(name,'PPtr',12,(I('m_FileID'),N('m_PathID','long',8)))
def A(name):return N(name,'vector',-1,(N('Array','#49',-1,(I('size'),P('data'))),))
type_defs=[];objects=[]
def typ(cl,fields):
 type_defs.append((cl,N('Base','Object',-1,tuple(fields))))
 return len(type_defs)-1
tex=typ(28,[S('#427'),I('m_Width'),I('m_Height'),I('m_TextureFormat'),N('image data','#894')])
ingredient=typ(114,[S('#427'),P('m_iconSprite')])
recipe=typ(114,[S('#427'),I('uID'),S('recipeName'),I('score'),I('type'),P('icon'),P('iconSO'),P('cookingStepIcon'),P('mixingIcon'),P('cookingStepSO'),A('compositionSOs'),A('optionalSOs')])
component=typ(114,[S('#427'),I('type'),P('icon'),P('cookingStepIcon'),P('mixingIcon'),A('compositionSOs'),A('optionalSOs')])
wrapper=typ(114,[S('#427'),S('assetPath'),S('bundleName'),P('asset')])
level=typ(114,[S('levelNameZH'),S('levelName'),S('sceneName'),A('recipes')])
def add(id,tid,data):objects.append((id,tid,data))
def tx(id,name,color):
 width=12;height=12;b=bytes(color)*(width*height)
 add(id,tex,st(name)+i(width)+i(height)+i(4)+i(len(b))+b)
for j in range(1,25):
 tx(j,'sharedTextureName' if j in (1,2) else 'synthIcon%02d'%j,((j*37)%255,(j*73)%255,(j*19)%255,255))
for j in range(1,17):add(100+j,ingredient,st('ingredient%02d'%j)+ptr(j))
# component graph 14 levels; depth 14 plus ingredient at 15; 16 exact ingredient occurrences, 30 modifiers
for j in range(14):
 refs=[101+j]+([301+j] if j==13 else [401+j])
 # IDs 400+j+1 next along chain; use leaf 115 for last
 if j==13:refs=[114,115]
 add(400+j,component,st('step%02d'%j)+i(2+j%2)+ptr(0)+ptr(17)+ptr(18)+arr(refs)+arr([]))
# cycle, excessive depth, invalid child, valid sibling, duplicate repeated ingredient, two wrappers
add(500,component,st('selfCycle')+i(2)+ptr(0)+ptr(17)+ptr(0)+arr([500])+arr([]))
for j in range(70):add(600+j,component,st('deep%02d'%j)+i(2+j%2)+ptr(0)+ptr(17)+ptr(0)+arr([601+j if j<69 else 101])+arr([]))
add(700,wrapper,st('rootIconWrapper')+st('synthetic/path')+st('')+ptr(16))
add(701,wrapper,st('ingredientWrapper')+st('synthetic/path')+st('')+ptr(116))
def rec(id,uid,name,kind,icon=1,iconSO=0,refs=(),cook=17,mix=18,optional=(),old_cook=0):
 add(id,recipe,st(name)+i(uid)+st(name)+i(84)+i(kind)+ptr(icon)+ptr(iconSO)+ptr(cook)+ptr(mix)+ptr(old_cook)+arr(refs)+arr(optional))
rec(1000,2100001,'StressFourteenStages',2,refs=[400,116])
rec(1001,2100002,'StressManyGroups',1,icon=2,refs=list(range(101,117))+[400,701])
rec(1002,2100003,'StressIconWrapper',2,icon=0,iconSO=700,refs=[701,101])
rec(1003,2100004,'StressCycle',2,icon=3,refs=[500,102])
rec(1004,2100005,'StressTooDeep',2,icon=4,refs=[600,103])
rec(1005,2100006,'StressIncompleteComponent',2,icon=5,refs=[999999,104])
rec(1006,2100007,'StressMissingRoot',2,icon=999999,refs=[101])
rec(1007,2100008,'StressExactRecovery',2,icon=999999,refs=[102])
rec(1008,2100008,'StressExactRecovery',2,icon=8,refs=[102])
rec(1009,2100009,'StressSameName',2,icon=1,refs=[103])
rec(1010,2100010,'StressSameName',2,icon=2,refs=[104])
rec(1011,2100011,'StressSharedUidA',2,icon=9,refs=[105])
rec(1012,2100011,'StressSharedUidB',2,icon=10,refs=[106])
rec(1013,2100012,'StressRepeatedIngredient',2,icon=11,refs=[101]*40)
# null child intentionally malformed; 0/3/4/5 all handled in current type switch
for j,k in enumerate([0,3,4,5]):rec(1014+j,2100013+j,'StressKind'+str(k),k,icon=12,refs=[101] if k in (4,5) else [101,102,103])
# Required vs optional structure, direct external PPtr, asset map lookup, shared DAG.
add(702,wrapper,st('privateRootIconWrapper')+st('assets/private_stress_icon')+st('private_stress')+ptr(0))
add(703,wrapper,st('privateIngredientWrapper')+st('assets/private_stress_ingredient')+st('private_stress')+ptr(0))
rec(1018,2100017,'StressOptionalIngredient',2,icon=13,refs=[101,102],optional=[103,104])
rec(1019,2100018,'StressPrivateAssetMap',2,icon=0,iconSO=702,refs=[703,101])
rec(1020,2100019,'StressPrivateExternalPPtr',2,icon=(1,9001),refs=[(1,9002),102])
# Heavy bounded DAG: repeated subtree valid 4^4 expanded leaves if naively traversed.
for j in range(4):add(800+j,component,st('dag%02d'%j)+i(2+j%2)+ptr(0)+ptr(17)+ptr(18)+arr([801+j if j<3 else 101]*4)+arr([]))
rec(1021,2100020,'StressExplosiveSharedDAG',2,icon=14,refs=[800])
# Parent atlas Texture2D's named asset maps to texture, not a Sprite. The
# preload range contains an unrelated Sprite and two matching Sprite subassets;
# first matching Sprite occupies right (blue) half, second left (red) half.
add(704,wrapper,st('subAssetSpriteWrapper')+st('assets/private_sprite_atlas')+st('private_stress')+ptr(0))
rec(1022,2100022,'StressAtlasSubAsset',2,icon=0,iconSO=704,refs=[101,102])
for j in range(48):add(1200+j,component,st('longStep%02d'%j)+i(2+j%2)+ptr(0)+ptr(17)+ptr(18)+arr([1201+j if j<47 else 101])+arr([]))
rec(1023,2100023,'StressFortyEightStages',2,icon=15,refs=[1200])
# Extremely wide shared DAG. Compact fixture, 8^6 leaves if fully expanded.
for j in range(6):add(1300+j,component,st('explosion%02d'%j)+i(2+j%2)+ptr(0)+ptr(17)+ptr(18)+arr([1301+j if j<5 else 101]*8)+arr([]))
rec(1024,2100024,'StressBudgetExhausted',2,icon=16,refs=[1300])
rec(1025,2100025,'StressLegacyCooked',0,icon=9,refs=[101],old_cook=101)
rec(1026,2100026,'StressUnknownType',99,icon=9,refs=[101])
add(2000,level,st('压力测试合成关卡')+st('Stress A')+st('scene_stress')+arr([1000,1001,1002,1003,1004,1005,1006,1007,1009,1010,1011,1013,1014,1015,1016,1017,1018,1019,1020,1021,1022,1023,1024,1025,1026]))
add(2001,level,st('压力测试同UID关卡')+st('Stress B')+st('scene_stress_b')+arr([1012]))
add(2002,level,st('压力测试同UID同关卡')+st('Stress C')+st('scene_stress_c')+arr([1011,1012]))
# UnityFS raw, SerializedFile 17, tree local strings/custom field names.
def tree(root):
 strings=bytearray();offsets={}
 def off(v):
  if v.startswith('#') and v[1:].isdigit():return 0x80000000|int(v[1:])
  if v not in offsets:offsets[v]=len(strings);strings.extend(c(v))
  return offsets[v]
 rows=[]
 def walk(node,d):
  name,t,size,kids,flags=node
  rows.append(s.pack('<HBBIIiII',1,d,0,off(t),off(name),size,len(rows),flags))
  for x in kids:walk(x,d+1)
 walk(root,0)
 return i(len(rows))+i(len(strings))+b''.join(rows)+strings
def unity_bundle(type_defs,objects,name,externals=()):
 meta=c('2017.4.8f1')+i(19)+b'\x01'+i(len(type_defs))
 for cl,root in type_defs:meta+=i(cl)+b'\0'+s.pack('<h',0)+b'\0'*(32 if cl==114 else 16)+tree(root)
 meta+=i(len(objects)); data=bytearray()
 for oid,tid,raw in objects:
  while (20+len(meta))%4:meta+=b'\0'
  meta+=q(oid)+i(len(data))+i(len(raw))+i(tid)
  data.extend(raw)
  while len(data)%4:data.append(0)
 meta+=i(0)+i(len(externals))
 for ext in externals:meta+=c('')+b'\0'*20+c(ext)
 offset=(20+len(meta)+15)//16*16
 serial=u(len(meta))+u(offset+len(data))+u(17)+u(offset)+b'\0'*4+meta+b'\0'*(offset-20-len(meta))+data
 table=b'\0'*16+u(1)+u(len(serial))+u(len(serial))+s.pack('>H',0)+u(1)+w(0)+w(len(serial))+u(0)+c(name)
 header=c('UnityFS')+u(6)+c('2017.4.8f1')+c('2017.4.8f1')
 total=len(header)+8+4+4+4+len(table)+len(serial)
 return header+w(total)+u(len(table))+u(len(table))+u(0)+table+serial
bundle=unity_bundle(type_defs,objects,'synth-stress.assets',('private-stress.assets',))
(d/'info_stress').write_bytes(bundle)
# Separate private UnityFS bundle with asset map, and external pointer resolution.
def F(name):return N(name,'#161',4)
def Rect(name):return N(name,'Rectf',16,tuple(F(a) for a in ['x','y','width','height']))
def Vec(name):return N(name,'Vector4f',16,tuple(F(a) for a in ['x','y','z','w']))
sprite_type=(213,N('Base','Object',-1,(S('#427'),N('m_RD','SpriteRenderData',-1,(P('texture'),I('settingsRaw'),Rect('textureRect'))),Rect('m_Rect'),Vec('m_Border'))))
private_types=[type_defs[tex],type_defs[ingredient],(142,N('Base','AssetBundle',0)),sprite_type]
def sprite_raw(name,texture,x,w,h):
 rect=s.pack('<ffff',x,0,w,h)
 return st(name)+ptr(texture)+i(64)+rect+rect+b'\0'*16
red=bytes((250,40,50,255));blue=bytes((20,70,230,255))
atlas=(red*10+blue*10)*12
private_objects=[(9001,0,st('private_real_icon')+i(12)+i(12)+i(4)+i(576)+bytes((220,50,110,255))*144),
 (9002,1,st('private_ingredient')+ptr(9001)),
 (9003,2,st('privateAssetMap')+i(3)+ptr(9013)+ptr(9012)+ptr(9011)+i(3)+st('assets/private_stress_icon')+i(0)+i(0)+ptr(9001)+st('assets/private_stress_ingredient')+i(0)+i(0)+ptr(9002)+st('assets/private_sprite_atlas')+i(0)+i(3)+ptr(9010)),
 (9010,0,st('private_atlas_parent')+i(20)+i(12)+i(4)+i(len(atlas))+atlas),
 (9011,3,sprite_raw('atlas_left_red',9010,0,10,12)),
 (9012,3,sprite_raw('atlas_right_blue',9010,10,10,12)),
 (9013,3,sprite_raw('unrelated_sprite',9001,0,12,12))]
(d/'private_stress').write_bytes(unity_bundle(private_types,private_objects,'private-stress.assets'))
# A second installed map with colliding private bundle filename, serialized file basename,
# path ID and asset path, but different pixels. Identity resolution must remain map-scoped.
other=d.parent/'stress-other';other.mkdir(exist_ok=True)
other_private=[(9001,0,st('private_other_icon')+i(12)+i(12)+i(4)+i(576)+bytes((20,130,250,255))*144),*private_objects[1:]]
(other/'private_stress').write_bytes(unity_bundle(private_types,other_private,'private-stress.assets'))
other_rec=st('StressOtherMapPrivate')+i(2100021)+st('StressOtherMapPrivate')+i(84)+i(1)+ptr((1,9001))+ptr(0)+ptr(0)+ptr(0)+ptr(0)+arr([(1,9002)])+arr([])
other_level=st('合成另一张地图')+st('Stress Other')+st('scene_stress_other')+arr([4000])
(other/'info_stress_other').write_bytes(unity_bundle(type_defs,[(4000,recipe,other_rec),(4001,level,other_level)],'synth-stress-other.assets',('private-stress.assets',)))
(other/'scene_stress_other').write_bytes(b'fixture marker only; not playable')
for f in ['scene_stress','scene_stress_b','scene_stress_c']:(d/f).write_bytes(b'fixture marker only; not playable')
print('Raw UnityFS bytes',len(bundle),'SerializedFile objects',len(objects),'type trees',len(type_defs))
