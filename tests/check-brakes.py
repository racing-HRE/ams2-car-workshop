# Independent reader: compares each chassis before and after, byte by byte.
import struct
C=bytes.fromhex('4ba4817a');T={0x20:('B',1),0x21:('<i',4),0x22:('<f',4)};ok=0;bad=[]
for l in open('limits.tsv',encoding='utf-8-sig').read().split('\n'):
    if not l.strip(): continue
    f,m=l.strip().split('\t');k=float(m)/100;a=open('brakes0/'+f,'rb').read();b=open('brakes1/'+f,'rb').read();inside=set();n=0;good=len(a)==len(b);i=a.find(C)
    while i>0:
        n+=1;t=a[i-1]
        if t in T:
            q,z=T[t];x,=struct.unpack_from(q,a,i+4);y,=struct.unpack_from(q,b,i+4);inside|=set(range(i+4,i+4+z));good&=abs(y-x*k)<=.51
        i=a.find(C,i+4)
    good&=n==4 and all(a[p]==b[p] for p in range(len(a)) if p not in inside) and a!=b
    ok+=good
    if not good: bad.append((f,m,n))
print('chassis correct',ok,'wrong',bad[:10])
