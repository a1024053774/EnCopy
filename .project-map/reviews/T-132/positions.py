from pathlib import Path
from statistics import median
import sys
d=Path(__file__).parent
name=sys.argv[1]
frames={}
for l in (d/(name+'.log')).read_text().splitlines():
    w=l.split()
    if w[1]=='display':
        assert w[0] not in frames
        frames[w[0]]=float(w[2])
assert set(frames)=={str(i)+'-'+t for i in (1,2,3) for t in ('open','query')}
print('open',median(t for k,t in frames.items() if k.endswith('open')))
print('query',median(t for k,t in frames.items() if k.endswith('query')))
assert median(t for k,t in frames.items() if k.endswith('open')) < 292.79*.7
states=(d/(name+'-width.log')).read_text().splitlines()
assert len(states)==3 and all('=full' in x for x in states)
assert all('=narrow' not in x for x in states), 'clipped filters shown before content'
