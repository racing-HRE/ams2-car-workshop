# Independent reader: walks through the whole file and compares it field by field
import struct
SZ=[1,4,4,2]
FW,RW,FC,RC=(bytes.fromhex(x) for x in('23ec212a','83d385b9','ebdda812','1744ed31'))
def read(b):
    assert struct.unpack_from('<I',b,8)[0]==len(b);n=struct.unpack_from('<I',b,20)[0];assert struct.unpack_from('<I',b,36)[0]==40+n and 40+n+struct.unpack_from('<I',b,32)[0]==len(b)
    p,f=40,40+n;o=[]
    while p<f:
        t=b[p]&127;i=p;v=None
        if t in(0x20,0x21,0x22,0x23):p+=5+[1,4,4,8][t-0x20]
        elif t in(0x28,0x60):p+=5
        elif t==0x26:p+=6
        elif t==0x24:
            q=p+5
            if b[q]&15<=2:s=b[q];q+=1
            else:s=b[q]|b[q+1]<<8;q+=2
            v=[]
            for k in range(s&15):
                z=(s>>(4+2*k))&3;v.append(struct.unpack_from('<'+'bifh'[z],b,q)[0]);q+=SZ[z]
            p=q
        else:raise Exception('kind %x at %d'%(t,p))
        o.append((b[i],b[i+1:i+5],b[i+5:p],v))
    assert p==f;return o,b[f:]
ok=0;bad=[];n=0
for l in open('downforce.tsv',encoding='utf-8-sig').read().splitlines():
    f,d,m,name,measured=l.split('\t');n+=1
    try:
        a,ta=read(open('downforce0/'+f,'rb').read());b,tb=read(open('downforce1/'+f,'rb').read());assert ta==tb,'texts'
        extra=[x for x in b if x[1] in(FC,RC) and x[1] not in[y[1] for y in a]];assert all(x[3]==[0,0,0] for x in extra);b2=[x for x in b if not any(x is e for e in extra)];assert len(a)==len(b2),'count'
        changed=[(x,y) for x,y in zip(a,b2) if x[:3]!=y[:3]];assert {x[1] for x,y in changed}<={FW,RW} and changed,'another field changed'
        assert all(x[0]==y[0] and x[1]==y[1] and x[3][1:]==y[3][1:] for x,y in changed)
        total=sum(y[3][0]-x[3][0] for x,y in changed)*-3086.42/9.80665;assert abs(total-(float(m)-float(d)))<.5,'total %.1f'%total
        assert all(y[3][0]<=x[3][0] for x,y in changed),'sign';assert abs(float(measured)-float(m))<6,'measured '+measured;ok+=1
    except Exception as e: bad.append((f,str(e)))
print('downforce: correct',ok,'of',n,len(bad),bad[:8])
L=[l.split('\t') for l in open('downforce.tsv',encoding='utf-8-sig').read().splitlines()]
for x in L:
    if x[3] in('Chevrolet Chevette','BMW M4 GT3','Formula Ultimate Hybrid Gen3','Chevrolet Opala Stock Cars 1986','Alpine A110 GT4 Evo','Formula Vee Gen2'): print('  ',x[3],x[1],'kg, up to',x[2])
