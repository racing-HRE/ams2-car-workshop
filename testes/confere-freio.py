import struct
C=bytes.fromhex('4ba4817a');T={0x20:('B',1),0x21:('<i',4),0x22:('<f',4)};ok=0;er=[]
for l in open('max.tsv',encoding='utf-8-sig').read().split('\n'):
    if not l.strip(): continue
    f,m=l.strip().split('\t');k=float(m)/100;a=open('ch0/'+f,'rb').read();b=open('ch1/'+f,'rb').read();dentro=set();n=0;bom=len(a)==len(b);i=a.find(C)
    while i>0:
        n+=1;t=a[i-1]
        if t in T:
            q,z=T[t];x,=struct.unpack_from(q,a,i+4);y,=struct.unpack_from(q,b,i+4);dentro|=set(range(i+4,i+4+z));bom&=abs(y-x*k)<=.51
        i=a.find(C,i+4)
    bom&=n==4 and all(a[p]==b[p] for p in range(len(a)) if p not in dentro) and a!=b
    ok+=bom
    if not bom: er.append((f,m,n))
print('chassis certos',ok,'errados',er[:10])
