import argparse,json,pathlib,struct
p=argparse.ArgumentParser()
p.add_argument('--catalog',required=True,type=pathlib.Path)
p.add_argument('--cards',required=True,type=pathlib.Path)
a=p.parse_args()
j=json.loads(a.catalog.read_text(encoding='utf-8-sig'))
m=json.loads((a.cards/'index.json').read_text(encoding='utf8'))
keys={(str(r['uid'])+'|'+r['rawName']) for l in j['catalog'] for ph in l['phases'] for r in ph['recipes']}
assert set(m['cards'])==keys and not m['missing'] and m['wanted']==len(keys)
refs={}
def check(x):
    fn=x['src'].split('/')[-1];assert fn.startswith('s-') and fn.endswith('.png')
    b=(a.cards/fn).read_bytes()
    assert b[:8]==b'\x89PNG\r\n\x1a\n'
    assert struct.unpack('>II',b[16:24])==(x['width'],x['height'])
    refs[fn]=True
for k,v in m['cards'].items():
    assert k==str(v['uid'])+'|'+v['rawName']
    assert v['tiles'] and v['tiles'][0]['main']
    for i,t in enumerate(v['tiles']):
        assert all(type(c)==int and 0<=c<len(v['tiles']) and c!=i for c in t['children'])
        for sprite in t['main']+t['mod']:check(sprite)
for x in m['theme'].values():check(x)
assert m['theme']['top']['name']=='Top_Recipe_Background'
assert m['theme']['lower']['name']=='Recipe_Background'
print('PASS exact identities:',len(keys),'referenced PNGs:',len(refs),'native:',sum(x['kind']=='native-order-gui' for x in m['cards'].values()),'DIY:',sum(x['kind']=='diy-descriptor' for x in m['cards'].values()))
