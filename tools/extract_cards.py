"""Extract order card art from the installed game, no Unity process or external library.
Reads only the sprites explicitly referenced by the installed order definitions, native card
backdrops and the installed DIY recipe descriptors. Output is intended for personal local use.
"""
import argparse, pathlib, sys, runpy, collections, struct, zlib, hashlib, json, math
p=argparse.ArgumentParser(description=__doc__)
p.add_argument('--game',type=pathlib.Path,required=True)
p.add_argument('--catalog',type=pathlib.Path,required=True)
p.add_argument('--out',type=pathlib.Path,required=True)
p.add_argument('--coin',action='store_true',help='Also extract the actual game coin icon.')
a=p.parse_args(); game=a.game.resolve();out=a.out.resolve()
if out==game or game in out.parents: raise ValueError('Refusing to write inside game install')
out.mkdir(parents=True,exist_ok=True)
sys.argv=['extract_catalog.py','--game',str(game),'--out',str(out/'unused.json')]
m=runpy.run_path(str(pathlib.Path(__file__).with_name('extract_catalog.py')),run_name='oc2_catalog_reader')
obj=m['obj'];typed=m['typed'];deref=m['deref'];Bundle=m['Bundle'];readset=m['readset'];mount=m['mount'];amap=m['amap'];fs=m['fs'];F=m['F'];bybundle=m['bybundle']
catalog=json.loads(a.catalog.read_text(encoding='utf-8-sig'))['catalog']
wanted={(r['uid'],r['rawName']) for l in catalog for ph in l['phases'] for r in ph['recipes']}
stats=collections.Counter(); warnings=collections.defaultdict(list); sprite_cache={}; theme={}
def classid(f,k):return f.types[f.os[k][2]][0]
def png(w,h,pixels):
 def chunk(name,data):return struct.pack('>I',len(data))+name+data+struct.pack('>I',zlib.crc32(name+data)&0xffffffff)
 return b'\x89PNG\r\n\x1a\n'+chunk(b'IHDR',struct.pack('>IIBBBBB',w,h,8,6,0,0,0))+chunk(b'IDAT',zlib.compress(b''.join(b'\x00'+pixels[i*w*4:(i+1)*w*4] for i in range(h)),9))+chunk(b'IEND',b'')
def rgb565(c):
 return ((c>>11)*255//31,((c>>5)&63)*255//63,(c&31)*255//31)
def mix(a,b,x,y,d):return tuple((aa*x+bb*y)//d for aa,bb in zip(a,b))
def pixels(f,k):
 v=obj(f,k);w,h,fmt=v['m_Width'],v['m_Height'],v['m_TextureFormat'];data=v['image data']
 if not data:
  st=v['m_StreamData'];name=st['path'].split('/')[-1];o,n=f.q.files[name];size=st['#795'];offset=st['offset'];assert 0<=offset<=n and 0<size<=n-offset
  data=f.q.slice(o+offset,size)
 assert 0<w<=4096 and 0<h<=4096 and len(data)
 stats['texture format '+str(fmt)]+=1
 buf=bytearray(w*h*4)
 if fmt in (10,12):
  stride=16 if fmt==12 else 8; bw=(w+3)//4;bh=(h+3)//4;assert len(data)>=bw*bh*stride
  for by in range(bh):
   for bx in range(bw):
    start=(by*bw+bx)*stride;al=None;ai=0
    if fmt==12:
     aa,ab=data[start:start+2];ai=int.from_bytes(data[start+2:start+8],'little')
     al=[aa,ab]+([(aa*(7-i)+ab*i)//7 for i in range(1,7)] if aa>ab else [(aa*(5-i)+ab*i)//5 for i in range(1,5)]+[0,255]);start+=8
    c0,c1,ci=struct.unpack_from('<HHI',data,start);c,d=rgb565(c0),rgb565(c1)
    pal=[c,d,mix(c,d,2,1,3),mix(c,d,1,2,3)] if fmt==12 or c0>c1 else [c,d,mix(c,d,1,1,2),(0,0,0)]
    for j in range(16):
     x=bx*4+j%4;y=by*4+j//4
     if x>=w or y>=h:continue
     ix=(ci>>(j*2))&3;alpha=al[(ai>>(j*3))&7] if al else (0 if c0<=c1 and ix==3 else 255)
     q=((h-1-y)*w+x)*4;buf[q:q+4]=bytes((*pal[ix],alpha))
 elif fmt==25:
  # BC7 occurs on some custom DIY icons; use the pinned, optional development-only decoder.
  deps=pathlib.Path(__file__).with_name('.card-deps')
  if deps.is_dir():sys.path.insert(0,str(deps))
  import texture2ddecoder
  raw=texture2ddecoder.decode_bc7(data,w,h)
  assert len(raw)==w*h*4
  for y in range(h):
   for x in range(w):
    q=(y*w+x)*4;b,g,r,alpha=raw[q:q+4]
    q=((h-1-y)*w+x)*4;buf[q:q+4]=bytes((r,g,b,alpha))
 elif fmt in (1,3,4,5,14):
  stride={1:1,3:3,4:4,5:4,14:4}[fmt];assert len(data)>=w*h*stride
  for y in range(h):
   for x in range(w):
    q=(y*w+x)*stride;v=data[q:q+stride]
    rgba={1:(255,255,255,v[0]),3:(*v,255),4:v,5:(v[1],v[2],v[3],v[0]),14:(v[2],v[1],v[0],v[3])}[fmt] if stride==4 else ((255,255,255,v[0]) if stride==1 else (*v,255))
    q=((h-1-y)*w+x)*4;buf[q:q+4]=bytes(rgba)
 else:raise ValueError('unsupported texture format '+str(fmt))
 return w,h,buf
def crop(w,h,buf,rect):
 x=max(0,int(math.floor(rect['x']))); y0=int(math.floor(rect['y'])); x2=min(w,int(math.ceil(rect['x']+rect['width'])));y1=max(0,h-int(math.ceil(rect['y']+rect['height'])));y2=min(h,h-y0)
 if x2<=x or y2<=y1:raise ValueError('bad sprite bounds')
 return x2-x,y2-y1,b''.join(buf[(row*w+x)*4:(row*w+x2)*4] for row in range(y1,y2))
def sprite(f,k,background=False,output_name=None):
 cache=(f.q.p,f.n,k,background,output_name)
 if cache in sprite_cache:return sprite_cache[cache]
 cl=classid(f,k)
 if cl==213:
  v=obj(f,k); rd=v['m_RD']; assert not v['m_SpriteAtlas'][1] and not rd['alphaTexture'][1], 'sprite atlas or alpha reference not supported'
  assert rd['settingsRaw']==64,'packed sprite rotation not supported'
  t,i=deref(f,rd['texture']);w,h,b=pixels(t,i)
  # Original sprite rect covers the full native icon; preserve padding to match Unity layout.
  # TextureRect is tight mesh bounds, retained only for shared texture/atlas sprite instances.
  r=v['m_Rect'];name=v['#427']
  if (round(r['width']),round(r['height']))!=(w,h) or r['x'] or r['y']:
   w,h,b=crop(w,h,b,rd['textureRect'])
  border=v['m_Border']
 elif cl==28:
  v=obj(f,k);w,h,b=pixels(f,k);name=v['#427'];border={'x':0,'y':0,'z':0,'w':0}
 else:raise ValueError('not a sprite or texture: '+str(cl))
 if not any(b[3::4]):raise ValueError('fully transparent icon')
 raw=png(w,h,b);filename=output_name or ('s-'+hashlib.sha256(raw).hexdigest()[:24]+'.png');target=out/filename
 if not target.exists():target.write_bytes(raw)
 result={'src':'/cards/'+filename,'name':name,'width':w,'height':h}
 if background:result['border']=border
 sprite_cache[cache]=result;return result
def icon(f,ref):
 if not ref or not ref[1]:return None
 z,i=deref(f,ref);return sprite(z,i)
def real_tiles(f,v):
 rows=[]
 for t in v['m_orderGuiDescription']:
  d=t['m_tileDefinition']; rows.append({'main':[icon(f,r) for r in d['m_mainPictures'] if r[1]],'mod':[icon(f,r) for r in d['m_modifierPictures'] if r[1]],'children':t['m_children']})
 if not rows or not rows[0]['main']:raise ValueError('missing native root art')
 return rows
def wrapper(f,k):
 v=obj(f,k)
 if v.get('asset') and v['asset'][1]:return deref(f,v['asset'])
 bundle=v.get('bundleName');path=v.get('assetPath','').lower()
 if bundle in bybundle and path:
  b=bybundle[bundle];return deref(b,amap(b)[path])
 raise ValueError('unresolved asset wrapper '+str(v.get('#427')))
def scriptname(f,v):
 try:
  x,k=deref(f,v['#490']);return obj(x,k)['m_ClassName']
 except Exception:return ''
def prefab_ingredient(f,k):
 visited=set()
 while (f,k) not in visited:
  visited.add((f,k)); v=obj(f,k); nxt=None; ingredient=None
  for cmp in v.get('m_Component',[]):
   z,i=deref(f,cmp['component'])
   if classid(z,i)!=114:continue
   q=obj(z,i)
   if q.get('m_nextPrefab') and q['m_nextPrefab'][1]:nxt=deref(z,q['m_nextPrefab'])
   for key in ('m_ingredientOrderNode','m_itemDefinition'):
    if q.get(key) and q[key][1]:ingredient=deref(z,q[key])
  if nxt:f,k=nxt;continue
  if ingredient:return ingredient
  raise ValueError('ingredient without native definition '+v.get('#427',''))
 raise ValueError('cyclic ingredient prefab')
def custom_icon(f,v,field='icon'):
 r=v.get(field)
 if r and r[1]:return icon(f,r)
 r=v.get(field+'SO')
 if r and r[1]:
  x,i=deref(f,r); z,k=wrapper(x,i);return sprite(z,k)
 return None
def component_art(f,k,depth=0):
 if depth>15:raise ValueError('recipe component recursion limit')
 v=obj(f,k);cl=classid(f,k)
 if v.get('assetPath'):
  z,i=wrapper(f,k);return component_art(z,i,depth+1)
 if cl==1:
  z,i=prefab_ingredient(f,k);return component_art(z,i,depth+1)
 if v.get('m_iconSprite') and v['m_iconSprite'][1]:return [icon(f,v['m_iconSprite'])],[]
 if v.get('m_orderGuiDescription'):
  tiles=real_tiles(f,v);main=[];mods=[]
  for t in tiles[1:]:
   main+=t['main'];mods+=t['mod']
  if not main:main=tiles[0]['main']
  return main,mods
 if 'compositionSOs' in v:
  main=[];mods=[]
  for rr in v['compositionSOs']:
   if not rr[1]:continue
   z,i=deref(f,rr);x,y=component_art(z,i,depth+1);main+=x;mods+=y
  for field in ('cookingStepIcon','mixingIcon'):
   try:
    x=custom_icon(f,v,field)
    if x:mods.append(x)
   except Exception as ex: warnings['modifier'].append(str(ex))
  if not main:
   x=custom_icon(f,v)
   if x:main=[x]
  return main,mods
 if v.get('m_composition'):
  main=[];mods=[]
  for rr in v['m_composition']:
   z,i=deref(f,rr);x,y=component_art(z,i,depth+1);main+=x;mods+=y
  return main,mods
 raise ValueError('unresolved component '+str(v.get('#427')))
def custom_tiles(f,k,v):
 root=custom_icon(f,v)
 if not root:raise ValueError('custom recipe icon missing')
 rows=[{'main':[root],'mod':[],'children':[]}]
 cl=v['type']; refs=v.get('compositionSOs',[])
 # The installed DIY runtime uses root art and composition tile(s) after migration of old recipe descriptors.
 if cl==1:
  for r in refs:
   if not r[1]:continue
   try:
    z,i=deref(f,r);main,mods=component_art(z,i)
    if main:rows[0]['children'].append(len(rows));rows.append({'main':main,'mod':mods,'children':[]})
   except Exception as ex:warnings['DIY ingredient'].append(v['recipeName']+': '+str(ex))
 elif cl in (0,2,3,4,5):
  # Old DIY data may have type=0 encoded before runtime migration. Only display directly resolved composition.
  main=[];mods=[]
  for r in refs:
   if not r[1]:continue
   try:
    z,i=deref(f,r);x,y=component_art(z,i);main+=x;mods+=y
   except Exception as ex:warnings['DIY ingredient'].append(v['recipeName']+': '+str(ex))
  for field in ('cookingStepIcon','mixingIcon'):
   try:
    x=custom_icon(f,v,field)
    if x:mods.append(x)
   except Exception as ex:warnings['DIY modifier'].append(v['recipeName']+': '+str(ex))
  if main:rows[0]['children']=[1];rows.append({'main':main,'mod':mods,'children':[]})
 return rows
# Readable Chinese captions for verified recipe identities; raw names remain unchanged.
LABELS={'BeefBurger': '原味汉堡', 'BeefBurgerCheese': '芝士汉堡', 'BeefBurgerWithGreensNCheese': '生菜芝士汉堡', 'BeefBurgerMax': '全料汉堡', 'Chicken_Burrito': '鸡肉卷饼', 'Mushroom_Burrito': '蘑菇卷饼', 'Meat_Burrito': '牛肉卷饼', 'Pancake_Plain': '原味松饼', 'Pancake_Chocolate': '巧克力松饼', 'Cake_Plain': '原味蛋糕', 'Cake_Carrot': '胡萝卜蛋糕', 'Cake_Chocolate': '巧克力蛋糕', 'ChickenNuggetsAndChips_ChipsOnly': '炸土豆（薯条）', 'ChickenNuggetsAndChips_ChickenOnly': '炸鸡块', 'ChickenNuggetsAndChips_All': '炸鸡薯条', 'Pasta_MeatOnly_New': '牛肉意面', 'Pasta_TomatoOnly_New': '番茄意面', 'Pasta_MushroomOnly_New': '蘑菇意面', 'Pasta_Marinara_New': '海鲜意面', 'MargheritaPizza': '玛格丽特披萨', 'PeperoniPizza': '意式腊肠披萨', 'ChickenPizza': '鸡肉披萨', 'Salad_Plain': '生菜沙拉', 'Salad_Tomato': '番茄沙拉', 'Salad_Cucumber': '黄瓜沙拉', 'SteamedSpecial_Fish': '清蒸鱼', 'SteamedSpecial_Meat': '牛肉蒸饺', 'SteamedSpecial_Carrot': '胡萝卜蒸饺', 'SteamedSpecial_Prawns': '虾仁蒸饺', 'Sushi_PlainFish': '鱼生刺身', 'Sushi_PlainPrawn': '虾刺身', 'Sushi_Fish': '鱼寿司', 'Sushi_Cucumber': '黄瓜寿司', 'Sushi_All': '鱼黄瓜寿司'}
def descriptor(f,v,key,kind,rows):
 if not rows or not rows[0]['main']:raise ValueError('empty card')
 # Make explicit that the visual came from the local game's exact recipe identity, never from aliases.
 paths=[x for t in rows for x in t['main']+t['mod']]
 return {'uid':key[0],'rawName':key[1],'kind':kind,'tiles':rows,'spriteCount':len(paths),'sourceBundle':f.q.p.name,'displayName':LABELS.get(key[1])}
if a.coin:
 # Resolve the game asset by verified object name, never download or synthesize an icon.
 found=None
 for f in sorted(fs,key=lambda v:(v.q.p.name!='bundle22',v.q.p.name,v.n)):
  for k in f.os:
   if classid(f,k) not in (213,28):continue
   try:
    v=obj(f,k)
    if v.get('#427')=='coin_icon':
     found=sprite(f,k,output_name='coin.png');break
   except Exception:continue
  if found:break
 if not found:raise ValueError('Native coin_icon not found in this installation')
 print('native coin',found['width'],found['height'],flush=True)
cards={}
for f in list(fs):
 for k in typed(f,'m_topDisplayConfig'):
  try:
   v=obj(f,k)
   for part,field in [('top','m_topDisplayConfig'),('lower','m_displayConfig')]:
    z,i=deref(f,v[field]['m_background']); s=obj(z,i)['#427']
    if s in ('Recipe_Background','Top_Recipe_Background'):theme[part]=sprite(z,i,True)
  except Exception as ex:warnings['native background'].append(str(ex))
 for k in typed(f,'m_orderGuiDescription'):
  try:
   v=obj(f,k);key=(v.get('m_uID'),v.get('#427'))
   if key not in wanted or key in cards:continue
   cards[key]=descriptor(f,v,key,'native-order-gui',real_tiles(f,v))
  except Exception as ex:warnings['native recipe'].append(str(ex))
print('native',len(cards),'backgrounds',list(theme),flush=True)
install=game/'BepInEx/plugins/OC2DIYLevel'
if install.is_dir():
 mount(sorted(p for p in install.glob('common*') if p.is_file()))
 infos=[]
 for pth in sorted((install/'levels').glob('*/info_*')):
  try:
   bs=readset(Bundle(pth));F.update({z.n.lower():z for z in bs});infos.extend(bs)
  except Exception as ex:warnings['DIY metadata'].append(pth.name+': '+str(ex))
 for f in infos:
  for k in typed(f,'levelNameZH'):
   try:
    v=obj(f,k)
    for rr in v['recipes']:
     try:
      z,i=deref(f,rr);q=obj(z,i);key=(q.get('uID'),q.get('recipeName'))
      if key not in wanted or key in cards:continue
      cards[key]=descriptor(z,q,key,'diy-descriptor',custom_tiles(z,i,q))
     except Exception as ex:warnings['DIY recipe'].append(str(q.get('recipeName','?'))+': '+str(ex))
   except Exception as ex:warnings['DIY level'].append(str(ex))
# Do not map by name alone or invent replacements for unavailable art.
missing=sorted(wanted-set(cards));payload={'version':1,'source':'Installed Unity recipe sprites and native order-card backgrounds','wanted':len(wanted),'count':len(cards),'theme':theme,'cards':{str(u)+'|'+n:cards[(u,n)] for u,n in sorted(cards)},'missing':[{'uid':u,'rawName':n} for u,n in missing],'warnings':dict(warnings)}
if not theme.get('top') or not theme.get('lower'):raise ValueError('native backgrounds unavailable')
target=out/'index.json';tmp=out/'index.json.new';tmp.write_text(json.dumps(payload,ensure_ascii=False,separators=(',',':')),encoding='utf-8');tmp.replace(target)
print('cards',len(cards),'wanted',len(wanted),'sprites',len(list(out.glob('s-*.png'))),'missing',missing,'stats',dict(stats),flush=True)
print('warnings',[(k,len(v),v[:5]) for k,v in warnings.items()],flush=True)
