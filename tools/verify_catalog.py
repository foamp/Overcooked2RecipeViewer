"""Validate the metadata contract and this machine's independently checked catalog examples."""
import argparse, json, pathlib, collections
from math import isfinite
if not __debug__: raise SystemExit('Do not disable assertions in a validation run.')
args=argparse.ArgumentParser()
args.add_argument('path',type=pathlib.Path,nargs='?',default=pathlib.Path(__file__).with_name('catalog.json'))
args.add_argument('--reference-installation',action='store_true',help='Check the original reference installation examples.')
o=args.parse_args(); root=json.loads(o.path.read_bytes()); L=root['catalog']; assert root['version']==1 and L
seen={}; scenes=collections.defaultdict(list); nr=0
for lv in L:
 assert type(lv['isDiy']) is bool and ('isCompetitive' not in lv or type(lv['isCompetitive']) is bool)
 k=lv['levelKey'].casefold(); assert k and k not in seen;seen[k]=lv
 assert lv['displayName'] and lv['sceneName']==lv['scenes'][0] and len(lv['scenes'])==len(set(lv['scenes']))
 for sc in lv['scenes']: assert sc and not any(x in sc for x in '/\\:');scenes[sc.casefold()].append(lv)
 ids=set()
 for ph in lv['phases']:
  ix=ph['phaseIndex'];assert type(ix) is int and ix>=0 and ix not in ids;ids.add(ix)
  uid=set()
  for r in ph['recipes']:
   assert isinstance(r['uid'],int) and r['uid']!=0 and r['uid'] not in uid and r['rawName'] and r['displayName'] and type(r['baseScore']) is int
   uid.add(r['uid']);nr+=1
  assert uid
 assert ids
for lv in L:
 assert set(lv.get('sharedScenes',[]))=={s for s in lv['scenes'] if len(scenes[s.casefold()])>1}
 assert set(lv.get('ambiguousScenes',[])).issubset(lv.get('sharedScenes',[]))
if o.reference_installation:
 assert len(L)==204 and sum(1 for x in L if x['isDiy'])==69
 test=seen['diy_s_test_level'];rs=test['phases'][0]['recipes'];assert test['displayName']=='测试 1' and len(rs)==34
 trip={r['rawName']:(r['uid'],r['baseScore']) for r in rs}
 assert trip['ChickenNuggetsAndChips_ChickenOnly']==(36890,40) and trip['ChickenNuggetsAndChips_ChipsOnly']==(36891,40) and trip['BeefBurger']==(22012,40)
 assert seen['dlc_-1_s_sushi_1_1']['displayName']=='1-1'
 b=seen['dlc_2_s_beach_1_2'];assert b['displayName']=='1-2' and {r['rawName'] for r in b['phases'][0]['recipes']}=={'MelonSmoothie','MegaSmoothie','StrawberrySmoothie','BananaPineappleSmoothie','BananaSmoothie'}
 assert len(seen['dlc_2_s_beach_special']['phases'])==4
 assert 's_inside_1_3' in [s.casefold() for s in seen['dlc_8_s_inside_1_3']['ambiguousScenes']]
 assert not any(x['sceneName'].casefold() in ('s_pear_1','s_moon_1_6') for x in L)
print('PASS:',len(L),'unique levels,',sum(len(x['phases']) for x in L),'phases,',nr,'level-phase recipe entries.')
