"""Build a recipe-catalog snapshot from this user's Overcooked! 2 installation.
Reads metadata and resolves typed asset references only; makes no changes to the game.
Python 3.9+ standard library. Tested specifically with Unity 2017.4.8f1, serialized format 17.
"""
import struct, pathlib, collections, sys, json, re, math, argparse, functools, os, tempfile
if not __debug__: raise SystemExit("Use Python without -O; structural checks are required.")
parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument('--game',required=True,type=pathlib.Path,help='Overcooked! 2 install directory')
parser.add_argument('--out',required=True,type=pathlib.Path,help='Output metadata JSON (not inside the game installation)')
args=parser.parse_args()

class R:
 def __init__(self,b,o=0): self.b=b;self.i=o
 def rd(self,n):
  assert self.i+n<=len(self.b)
  v=self.b[self.i:self.i+n]; self.i+=n;return v
 def s(self): i=self.i;j=self.b.index(0,i); self.i=j+1;return self.b[i:j].decode()
 def u(self,f): u=struct.unpack_from(f,self.b,self.i);self.i+=struct.calcsize(f);return u[0] if len(u)==1 else u
 def align(self): self.i=(self.i+3)&~3
 def string(self): n=self.u('<I');v=self.rd(n).decode();self.align();return v
 def ptr(self): return self.u('<iq')

from functools import lru_cache
def decode_lz4(src,want):
 """Decode an independent LZ4 block; bound every source and output span."""
 pos=0; out=bytearray(); end=len(src)
 def ext(n):
  nonlocal pos
  if n==15:
   while True:
    assert pos<end; add=src[pos];pos+=1;n+=add
    if add!=255:break
  return n
 while pos<end:
  tag=src[pos];pos+=1;n=ext(tag>>4);assert pos+n<=end and len(out)+n<=want
  out.extend(src[pos:pos+n]);pos+=n
  if pos==end:break
  assert pos+2<=end;dist=src[pos]|src[pos+1]<<8;pos+=2
  n=ext(tag&15)+4;assert 0<dist<=len(out) and len(out)+n<=want
  start=len(out)-dist
  if dist>=n:out.extend(out[start:start+n])
  else:
   seq=out[start:];q,rem=divmod(n,dist);out.extend(seq*q);out.extend(seq[:rem])
 assert len(out)==want;return bytes(out)

def de(data,orig,kind):
 assert 0<=orig<=256*1024*1024
 if kind==0: assert len(data)==orig;return data
 if kind==1:
  import lzma
  dec=lzma.LZMADecompressor(format=lzma.FORMAT_ALONE,memlimit=256*1024*1024)
  b=dec.decompress(data[:5]+struct.pack('<Q',orig)+data[5:],max_length=orig+1);assert len(b)==orig;return b
 assert kind in (2,3),kind
 return decode_lz4(data,orig)
@lru_cache(maxsize=32)
def block_read(path,offset,c,u,kind):
 with path.open('rb') as f:f.seek(offset);data=f.read(c)
 assert len(data)==c;return de(data,u,kind)
class Bundle:
 def __init__(self,p):
  with p.open('rb') as fh:b=fh.read(4096)
  r=R(b);assert r.s()=='UnityFS' and r.u('>I')==6; r.s();r.s();size,c,u,flg=r.u('>QIII');self.p=p
  with p.open('rb') as fh:fh.seek(size-c if flg&128 else r.i);hdr=R(de(fh.read(c),u,flg&63))
  self.start=r.i+(0 if flg&128 else c);hdr.rd(16);self.blocks=[hdr.u('>IIH') for _ in range(hdr.u('>I'))]; self.files={}
  for _ in range(hdr.u('>I')):o,s,f=hdr.u('>QQI');n=hdr.s();self.files[n]=(o,s)
 def data(self,n):
  o,s=self.files[n];return self.slice(o,s)
 def slice(self,off,sz):
  with self.p.open('rb') as f:
   o=0;c=self.start;parts=[]
   for u,b,flag in self.blocks:
    if off<o+u and o<off+sz:
     raw=block_read(self.p,c,b,u,flag&63); parts.append(raw[max(0,off-o):min(u,off+sz-o)])
    c+=b;o+=u
  return b''.join(parts)

class File:
 def __init__(self,q,n):
  self.q=q;self.n=n; off,size=q.files[n];self.off=off; self.size=size
  b=q.slice(off,min(64,size));meta,sz,ver,self.base=struct.unpack_from('>4I',b)
  assert ver==17 and sz==size and 0<meta<64*1024*1024,(ver,size,sz);r=R(q.slice(off,meta+20),20);self.version=r.s();assert self.version=='2017.4.8f1',self.version;r.rd(4);tree=r.u('B'); assert tree
  self.types=[]
  for _ in range(r.u('<I')):
   c,st,sc=r.u('<iBh');r.rd(32 if c==114 else 16)
   cnt,nstr=r.u('<II'); ns=r.rd(cnt*24); strs=r.rd(nstr)
   self.types.append((c,ns if c in (1,4,28,114,115,213,687078895) else b'',strs if c in (1,4,28,114,115,213,687078895) else b''))
  self.os={}
  for _ in range(r.u('<I')):
   r.align();p,o,s,t=r.u('<qIIi');self.os[p]=(o,s,t)
  for _ in range(r.u('<I')):r.rd(4);r.align();r.rd(8)
  self.ext=['']
  for _ in range(r.u('<I')):r.s();r.rd(20);self.ext.append(r.s().split('/')[-1].lower())
 def raw(self,p):
  o,sz,t=self.os[p];return self.q.slice(self.off+self.base+o,sz)
 def nodes(self,t):
  c,ns,ss=self.types[t]
  def string(i):return '#'+str(i&0x7fffffff) if i>>31 else ss[i:ss.index(0,i)].decode()
  return [(lvl,string(tp),string(nm),sz,flag) for ver,lvl,arr,tp,nm,sz,idx,flag in struct.iter_unpack('<HBBIIiiI',ns)]
def readset(q):return [File(q,n) for n in q.files if ('/' not in n and not n.lower().endswith(('.ress','.resource')))]
G=args.game.resolve()
D=G/'Overcooked2_Data'
S=D/'StreamingAssets'/'Windows'


@functools.lru_cache(512)
def tree(a,t):
 nod=a.nodes(t); root=None; stack=[]
 for lvl,*v in nod:
  node=(*v,[])
  if lvl:stack[lvl-1][-1].append(node)
  else:root=node
  stack[lvl:]=[node]
 return root
def readnode(r,nd):
 tp,nm,sz,flag,children=nd
 if tp=='#840':v=r.string()
 elif tp=='#894':v=r.rd(r.u('<I'))
 elif tp=='#49':
  num=r.u('<i'); assert 0<=num<=1_000_000,num
  v=[readnode(r,children[1]) for _ in range(num)]
 elif len(children)==2 and children[0][1]=='m_FileID' and children[1][1]=='m_PathID':v=r.ptr()
 elif len(children)==1 and children[0][0]=='#49':v=readnode(r,children[0])
 elif children:v={x[1]:readnode(r,x) for x in children}
 elif tp=='#161':v=r.u('<f')
 elif sz in (1,2,4,8):v=r.u({1:'<B',2:'<h',4:'<i',8:'<q'}[sz])
 else: assert sz>=0,(tp,nm);v=r.rd(sz)
 if flag&0x4000:r.align()
 return v
@functools.lru_cache(3000)
def obj(a,p):
 r=R(a.raw(p));v=readnode(r,tree(a,a.os[p][2]));assert r.i==len(r.b),(a.n,p,r.i,len(r.b));return v
@functools.lru_cache(100)
def amap(a):
 p=next(p for p,o in a.os.items() if a.types[o[2]][0]==142);r=R(a.raw(p));r.string();cnt=r.u('<I'); r.rd(cnt*12);ret={}
 for _ in range(r.u('<I')):key=r.string().lower();r.rd(8);ret[key]=r.ptr()
 return ret


F={} # case-insensitive SerializedFile basename -> source asset
fs=[]
def mount(files):
 for p in files:
  q=Bundle(p)
  for a in readset(q):
   fs.append(a); F[a.n.lower()]=a
def deref(a,ref):
 f,p=ref
 if not p: return None,0
 b=a if f==0 else F[a.ext[f]]
 if p not in b.os:raise KeyError((a.n,ref,b.n))
 return b,p
def typed(a,field):
 key=field.encode()+b'\0';tt={i for i,(c,_,s) in enumerate(a.types) if c==114 and key in s}
 return [p for p,(_,_,t) in a.os.items() if t in tt]
mount(sorted(S.glob('bundle*')))


def recipe(z,p,score):
 v=obj(z,p); uid=v['m_uID'];name=v['#427']
 if not name or type(uid)!=int or uid==0 or type(score)!=int or not (-10000<=score<=10000):raise ValueError('invalid order metadata')
 return {'uid':uid,'rawName':name,'displayName':name,'baseScore':score}
def level(k,scenes,label,group,diy,typ,ph):
 return dict(levelKey=k,sceneName=scenes[0],scenes=scenes,displayName=label,groupName=group,isDiy=diy,roundType=typ,phases=[{'phaseIndex':i,'title':('主阶段' if len(ph)==1 else '阶段 '+str(i+1)),'recipes':v} for i,v in enumerate(ph) if v])
def phadd(ph,idx,rec):
 while len(ph)<=idx:ph.append([])
 if not any(old['uid']==rec['uid'] for old in ph[idx]): ph[idx].append(rec)
def extract_diy(install):
 out=[];warnings=[]
 if not install.is_dir():return [],[]
 commons=sorted(p for p in install.glob('common*') if p.is_file())
 mount(commons)
 for p in sorted((install/'levels').glob('*/info_*')):
  try:
   bundles=readset(Bundle(p)); F.update({z.n.lower():z for z in bundles})
   for z in bundles:
    for ref in typed(z,'levelNameZH'):
     v=obj(z,ref);sc=v.get('sceneName','')
     if not sc or pathlib.Path(sc).name!=sc or not (p.parent/sc).is_file():continue
     try:
      ph=[[]]
      for f in v['recipes']:
       y,i=deref(z,f);u=obj(y,i);bn=u.get('bundleName')
       if all(key in u for key in ('recipeName','uID','score')):
        # OC2DIYLevel.CustomRecipe*Impl sets OrderDefinitionNode.name and m_uID from exactly these fields.
        uid=u['uID'];name=u['recipeName'];score=u['score']
        if type(uid)!=int or uid==0 or not name or type(score)!=int:raise ValueError('无效自定义菜谱字段')
        phadd(ph,0,dict(uid=uid,rawName=name,displayName=name,baseScore=score));continue
       assetPath=u.get('assetPath','').lower()
       if not bn or pathlib.Path(bn).name!=bn or not assetPath:raise ValueError('自定义/未解析的菜谱引用')
       if bn not in bybundle: raise ValueError('不存在的菜谱包 '+bn)
       res=bybundle[bn];ms=amap(res);y,i=deref(res,ms[assetPath]);phadd(ph,0,recipe(y,i,u['score']))
      if ph[0]:out.append(level('diy_'+sc.lower(),[sc],v['levelNameZH'] or v['levelName'], '自定义关卡 (DIY)',True,'Normal',ph))
     except Exception as e:warnings.append(f'{sc}: {e}')
  except Exception as e:warnings.append(f'{p.parent.name}: {e}')
 return out,warnings
bybundle={a.q.p.name:a for a in fs}


def directory_ref(a,p):
 roots=[(a,p)];seen=set()
 while roots:
  z,k=roots.pop()
  if (z,k) in seen:continue
  seen.add((z,k))
  go=obj(z,k)
  for cmp in go.get('m_Component',[]):
   b,i=deref(z,cmp['component'])
   if b is None:continue
   cl,_,ss=b.types[b.os[i][2]]
   if cl==114 and b'm_sceneDirectory\0' in ss:
    v=obj(b,i)
    if 'm_sceneDirectory' in v:return deref(b,v['m_sceneDirectory'])
   elif cl==4:
    for ref in obj(b,i).get('m_Children',[]):
     f,j=deref(b,ref); roots.append(deref(f,obj(f,j)['#374']))
 return None,0
def namesafe(scene):
 return re.sub('[^0-9A-Za-z_-]','_',scene)
def offlevel(a,e,dlc,vs):
 ph=[];sc=[];typ=None
 phase_names={}
 for v in e.get('SceneVarients',[]):
  b,i=deref(a,v['LevelConfig'])
  if not b:continue
  cfg=obj(b,i); scpt,j=deref(b,cfg['#490']);cc=obj(scpt,j)['m_ClassName']
  ru={'CampaignLevelConfig':'Normal','ScriptedCampaignLevelConfig':'Scripted','DynamicCampaignLevelConfig':'Dynamic','BossCampaignLevelConfig':'Boss'}.get(cc)
  if ru is None:continue
  sr=v['SceneName']
  if not sr or pathlib.Path(sr).name!=sr or sr.casefold() not in officialscenes: raise ValueError('场景不在本机资源中')
  if sr not in sc:sc.append(sr)
  typ=typ or ru
  # Existing LevelCatalogService merges all player variants and uses the primary variant's round type.
  if 'm_rounds' in cfg:
   if len(cfg['m_rounds'])!=1: raise ValueError('非单 round 配置不支持')
   rd=cfg['m_rounds'][0]
  else:rd=cfg['m_data']
  def add_list(ix,b,ref):
   if not ref[1]:return
   u,m=deref(b,ref);entries=obj(u,m)['m_recipes'];add_entries(ix,u,entries)
  def add_entries(ix,b,entries):
   for entry in entries:
    dest,k=deref(b,entry['m_order'])
    if dest: phadd(ph,ix,recipe(dest,k,entry['m_scoreForMeal']))
  if rd.get('Phases'):
   for ix,x in enumerate(rd['Phases']):add_list(ix,b,x['Recipes'])
  else:
   add_list(0,b,rd['m_recipes']);add_entries(0,b,rd.get('m_manualOrder',[]))
 if not sc or not any(ph):return None
 group=('对战' if vs else '合作')+' · '+('本体' if dlc==-1 else 'DLC '+str(dlc))
 label=e['Label']
 # UI uses the real scene identifier if the asset only provides an untranslated localization key.
 display=(label+' · '+sc[0]) if label and not ('.' in label or label==sc[0]) else sc[0]
 k=('vs_' if vs else 'dlc_')+str(dlc)+'_'+namesafe(sc[0])
 ans=level(k,sc,display,group,False,typ,ph);ans.update(dlcId=dlc,isCompetitive=bool(vs),sourceLabel=label,groupId=('vs_' if vs else 'coop_')+str(dlc))
 return ans
def official():
 found=[];skips=[];seen=set()
 for a in fs:
  for p in typed(a,'m_DLCId'):
   v=obj(a,p)
   if 'm_gameTypeSettings' not in v or 'MarkedForDeath' not in v:continue
   dlc=v['m_DLCId'];vs=v['m_gameTypeSettings']['Type']
   if dlc==0 or vs not in (0,1):continue
   g,go=deref(a,v['#374']);prefab=obj(g,go)['#427']
   if dlc==-1 and prefab not in ('CooperativeGameSession','CompetitiveGameSession'):continue
   if dlc!=-1 and prefab!=f'DLC{dlc:02d}_'+('CompetitiveGameSession' if vs else 'GameSession'):continue
   dr,j=directory_ref(g,go)
   if dr is None or (dr,j,dlc,vs) in seen:continue
   seen.add((dr,j,dlc,vs))
   for sortindex,e in enumerate(obj(dr,j).get('Scenes',[])):
    if not e['ActuallyAllowed'] or not e['SceneVarients']:continue
    try:
     entry=offlevel(dr,e,dlc,vs)
     if entry:entry['sortIndex']=sortindex;found.append(entry)
    except Exception as ex:skips.append(e['SceneVarients'][0].get('SceneName','?')+': '+str(ex))
 return found,skips
officialscenes={x.name.casefold() for x in S.iterdir() if x.is_file()}


def finish_metadata(cats):
 dlckeys={}
 for a in fs:
  for p in typed(a,'m_NameLocalizationKey'):
   v=obj(a,p); k=v.get('m_DLCID')
   if isinstance(k,int) and v.get('#427')==f'DLC{k:02d}':dlckeys[k]=v.get('m_NameLocalizationKey','')
 wanted={v.get('sourceLabel','') for v in cats}|set(dlckeys.values())|{'Text.Menu.Story'}
 labels={}
 for a in fs:
  for p,(o,sz,ti) in a.os.items():
   if a.types[ti][0]!=49 or sz<8 or sz>8*1024*1024:continue
   r=R(a.q.slice(a.off+a.base+o,min(sz,512)))
   try:name=r.string()
   except (IndexError,AssertionError,UnicodeError,struct.error):continue
   if not name.startswith('Localization') or not name.endswith((' - Shared',' - PC')):continue
   r=R(a.raw(p));r.string()
   try: rows=r.rd(r.u('<I')).decode('utf-8-sig').splitlines();idx=rows[0].split('\t').index('Chinese')
   except (IndexError,UnicodeError,ValueError):continue
   for ln in rows[1:]:
    f=ln.split('\t')
    if len(f)>idx and f[0] in wanted and f[idx].strip():labels[f[0]]=f[idx].strip()
 tokens={}
 fm=pathlib.Path(__file__).resolve().parents[1]/'src/OC2CustomOrderMod/Discovery/RecipeNameFormatter.cs'
 if fm.is_file():
  tokens={k.casefold():v for k,v in re.findall(r'\{\s*"([^"]+)"\s*,\s*"([^"]+)"\s*\}',fm.read_text(encoding='utf-8-sig'))}
 def translate(s):
  # Precise labels used by the reference two-player preset; keep rawName and UID for export.
  exact={'ChickenNuggetsAndChips_ChickenOnly':'炸鸡块','ChickenNuggetsAndChips_ChipsOnly':'炸土豆（薯条）','ChickenNuggetsAndChips_All':'炸鸡薯条','BeefBurger':'原味汉堡'}
  if s in exact:return exact[s]
  t=[v for v in re.split(r'[_ .\-]+|(?<=[a-z])(?=[A-Z])',s) if v];i=0;out=[];hit=False
  while i<len(t):
   for n in range(min(3,len(t)-i),0,-1):
    k=''.join(t[i:i+n]).casefold()
    if k in tokens:out.append(tokens[k]);hit=True;i+=n;break
   else:out.append(t[i]);i+=1
  return ' · '.join(out) if hit else s
 ss=collections.defaultdict(list)
 for v in cats:
  if not v['isDiy']:
   label=labels.get(v.get('sourceLabel')); k=v['dlcId']
   if label:v['displayName']=label
   if not v['isCompetitive'] and k in dlckeys and dlckeys[k] in labels:v['groupName']='DLC · '+labels[dlckeys[k]]
  for ph in v['phases']:
   for rec in ph['recipes']:rec['displayName']=translate(rec['rawName'])
  for s in v['scenes']:ss[s.casefold()].append(v)
 for v in cats:
  shared=[s for s in v['scenes'] if len(ss[s.casefold()])>1]
  if shared:v['sharedScenes']=shared
  gu=lambda t:tuple(tuple(r['uid'] for r in p['recipes']) for p in t['phases'])
  mixed=[s for s in shared if any(gu(v)!=gu(w) for w in ss[s.casefold()])]
  if mixed:v['ambiguousScenes']=mixed


def main():
 out=args.out.resolve()
 if G in out.parents or out==G:raise ValueError('Cannot write inside the game installation.')
 if out.suffix.lower()!='.json':raise ValueError('Use a .json output path.')
 off,skip=official()
 diy,sd=extract_diy(G/'BepInEx/plugins/OC2DIYLevel')
 levels={};collisions=set()
 for v in off+diy:
  k=v['levelKey'].casefold()
  if k in levels and levels[k]!=v:collisions.add(k);continue
  levels[k]=v
 for k in collisions:levels.pop(k,None);skip.append(k+': conflicting catalog definitions')
 cats=sorted(levels.values(),key=lambda x:(x['isDiy'],x.get('isCompetitive',False),x.get('dlcId',999),x.get('sortIndex',0),x['levelKey'].lower()))
 finish_metadata(cats)
 if not cats:raise ValueError('No verified levels; previous catalog is unchanged.')
 for a in cats:
  if not a['phases'] or not a['scenes'] or a['scenes'][0]!=a['sceneName']:raise ValueError(a['levelKey'])
  if len(set(a['scenes']))!=len(a['scenes']):raise ValueError('Duplicate scene')
  for ph in a['phases']:
   ids=[r['uid'] for r in ph['recipes']]
   if not ids or len(set(ids))!=len(ids):raise ValueError('Empty or ambiguous recipe list')
 # An extracted catalog represents installed data, not a purchased DLC entitlement or a live server state.
 payload={'version':1,'source':'本机 Overcooked! 2 UnityFS 2017.4.8f1 资源元数据（只读离线提取）','catalog':cats,
  'limitations':['只收录可解析、场景文件存在的官方厨房关和已安装 DIY 关，不含敌群／剧情／未验证场景。','官方菜单按 v1.2 合并 1–4 人变体菜池；安装的运行时 Mod 仍可能改变实际游戏菜池。','不包含受版权保护的游戏素材、音频、图标或脚本；未进行实机运行验证。'],'skipped':skip+sd}
 raw=(json.dumps(payload,ensure_ascii=False,separators=(',',':'))+'\n').encode('utf-8')
 out.parent.mkdir(parents=True,exist_ok=True)
 with tempfile.NamedTemporaryFile('wb',dir=out.parent,prefix='catalog-',suffix='.part',delete=False) as f:
  tmpp=pathlib.Path(f.name);f.write(raw)
 try: os.replace(tmpp,out)
 finally: tmpp.unlink(missing_ok=True)
 print(f"Verified {len(cats)} levels: {sum(not a['isDiy'] for a in cats)} official + {sum(a['isDiy'] for a in cats)} DIY; skipped {len(skip+sd)}. Wrote {out}.")
if __name__=='__main__':main()
