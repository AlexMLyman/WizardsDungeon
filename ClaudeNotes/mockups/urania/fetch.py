# Downloads the Urania's Mirror plates (1824, public domain) from Wikimedia Commons, 1920 px wide.
import json, urllib.request, urllib.error, urllib.parse, os, re, time
UA={'User-Agent':'constellation-mockup/1.0'}
def fetch(u):
    for wait in (0, 30, 60, 120, 240):
        time.sleep(wait)
        try: return urllib.request.urlopen(urllib.request.Request(u,headers=UA)).read()
        except urllib.error.HTTPError as e:
            if e.code != 429: raise
    raise RuntimeError('still rate limited')
def get(params):
    return json.loads(fetch('https://commons.wikimedia.org/w/api.php?'+urllib.parse.urlencode(params)))
r=get(dict(action='query',list='categorymembers',cmtitle="Category:Urania's Mirror",cmlimit=500,cmtype='file',format='json'))
titles=[m['title'] for m in r['query']['categorymembers'] if m['title'].startswith("File:Sidney Hall - Urania's Mirror - ") and 'original' not in m['title'].lower() and 'whole card' not in m['title'] and 'text right side up' not in m['title']]
best={}
for t in titles:
    base=re.sub(r'\.(jpg|png)$','',t[len("File:Sidney Hall - Urania's Mirror - "):])
    if base=='Canis Major': continue
    if base not in best or t.endswith('.jpg'): best[base]=t
os.makedirs('plates',exist_ok=True)
for base,t in sorted(best.items()):
    short=re.sub(r'[^A-Za-z]+','_',base.split(' (')[0]).strip('_')
    out='plates/%s.jpg'%short
    if os.path.exists(out): continue
    time.sleep(6)
    info=list(get(dict(action='query',titles=t,prop='imageinfo',iiprop='url',iiurlwidth=1920,format='json'))['query']['pages'].values())[0]['imageinfo'][0]
    data=fetch(info['thumburl'])
    open(out,'wb').write(data); print(short, len(data))
