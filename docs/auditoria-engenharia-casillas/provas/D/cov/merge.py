import xml.etree.ElementTree as E,glob,re,collections
L={}
for g in glob.glob('./probe-D/cov/part*/*/*.xml'):
  for c in E.parse(g).getroot().iter('class'):
    m=re.search(r'CncStudio\.Core/(.*)',c.get('filename').replace('\\','/'))
    if not m or 'obj/' in m.group(1): continue
    for l in c.iter('line'):
        k=(m.group(1),int(l.get('number'))); L[k]=max(L.get(k,0),int(l.get('hits')))
def agg(key):
    a=collections.defaultdict(lambda:[0,0])
    for (f,n),h in L.items(): a[key(f)][1]+=1; a[key(f)][0]+=h>0
    return a
print(sum(h>0 for h in L.values()),len(L),sum(h>0 for h in L.values())/len(L))
for k,(a,b) in sorted(agg(lambda f:f.split('/')[0]).items(),key=lambda x:x[1][0]/x[1][1]): print(k,a,b,round(100*a/b,1))
for k,(a,b) in sorted(((k,v) for k,v in agg(lambda f:f).items() if v[1]>=40),key=lambda x:x[1][0]/x[1][1])[:14]: print(k,a,b,round(100*a/b,1))
