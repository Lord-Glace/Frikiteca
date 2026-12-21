"""Generate the shared ODbL studio index from a Manami JSON.zst release (Python 3.14)."""
from compression import zstd
from pathlib import Path
import json, re, sys, gzip
data=json.loads(zstd.decompress(Path(sys.argv[1]).read_bytes()))
index={}
for f in data['data']:
    year=f['animeSeason'].get('year')
    if not year or not f['studios'] or f['type'] not in ('TV','MOVIE','ONA','OVA'): continue
    for name in [f['title']]+f['synonyms']:
        key=re.sub('[^a-z0-9]','',name.lower())
        if len(key)<3: continue
        k=str(year)+key
        v=','.join(sorted(f['studios']))
        if index.setdefault(k,v)!=v: index[k]=''
with gzip.GzipFile('android/assets/studios.gz','wb',mtime=0) as out:
    out.write(('# '+data['license']['url']+'\n').encode())
    for k,v in sorted(index.items()):
        if v: out.write((k+'|'+v+'\n').encode())
