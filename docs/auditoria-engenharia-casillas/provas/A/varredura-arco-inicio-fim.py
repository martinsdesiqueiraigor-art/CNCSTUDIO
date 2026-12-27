import re,sys,subprocess
fs=subprocess.run("find CAMINHO_DA_COPIA_COMPILADA/tests CAMINHO_DA_COPIA_COMPILADA/samples CAMINHO_DA_COPIA_COMPILADA/exemplos -name '*.nc' -o -name '*.mpf' -o -name '*.NC'| grep -v /bin/",shell=True,capture_output=True,text=True).stdout.split('\n')
for f in filter(None,fs):
    x=y=z=None;g=None;n=0;full=[];arcs=0
    for i,l in enumerate(open(f,errors='ignore'),1):
        l=re.sub(r'\([^)]*\)|;.*','',l).upper()
        w=re.findall(r'([A-Z])(-?\d*\.?\d+)',l)
        p=(x,y,z)
        has=False
        for a,v in w:
            v=float(v)
            if a=='G' and v in(0,1,2,3): g=v
            if a in 'XYZ': has=True
            if a=='X':x=v
            if a=='Y':y=v
            if a=='Z':z=v
        if g in(2,3) and ('I' in dict(w) or 'J' in dict(w) or 'K' in dict(w)):
            arcs+=1
            if (x,y)==p[:2] and (x,y,z)==p: full.append((i,l.strip()))
    if arcs: print(f.replace('CAMINHO_DA_COPIA_COMPILADA/',''),'arcos',arcs,'inicio=fim',len(full),full[:3])
