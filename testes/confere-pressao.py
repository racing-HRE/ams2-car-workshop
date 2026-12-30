# leitor independente: percorre o arquivo inteiro e compara campo a campo
import struct
SZ=[1,4,4,2]
FW,RW,FC,RC=(bytes.fromhex(x) for x in('23ec212a','83d385b9','ebdda812','1744ed31'))
def le(b):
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
        else:raise Exception('tipo %x em %d'%(t,p))
        o.append((b[i],b[i+1:i+5],b[i+5:p],v))
    assert p==f;return o,b[f:]
ok=0;er=[];n=0
for l in open('maxar.tsv',encoding='utf-8-sig').read().splitlines():
    f,d,m,nome,lido=l.split('\t');n+=1
    try:
        a,ta=le(open('ar0/'+f,'rb').read());b,tb=le(open('ar1/'+f,'rb').read());assert ta==tb,'textos'
        ex=[x for x in b if x[1] in(FC,RC) and x[1] not in[y[1] for y in a]];assert all(x[3]==[0,0,0] for x in ex);b2=[x for x in b if not any(x is e for e in ex)];assert len(a)==len(b2),'quantidade'
        mu=[(x,y) for x,y in zip(a,b2) if x[:3]!=y[:3]];assert {x[1] for x,y in mu}<={FW,RW} and mu,'mudou outro campo'
        assert all(x[0]==y[0] and x[1]==y[1] and x[3][1:]==y[3][1:] for x,y in mu)
        soma=sum(y[3][0]-x[3][0] for x,y in mu)*-3086.42/9.80665;assert abs(soma-(float(m)-float(d)))<.5,'soma %.1f'%soma
        assert all(y[3][0]<=x[3][0] for x,y in mu),'sinal';assert abs(float(lido)-float(m))<6,'lido '+lido;ok+=1
    except Exception as e: er.append((f,str(e)))
print('pressao do ar: certos',ok,'de',n,len(er),er[:8])
L=[l.split('\t') for l in open('maxar.tsv',encoding='utf-8-sig').read().splitlines()]
for x in L:
    if x[3] in('Chevrolet Chevette','BMW M4 GT3','Formula Ultimate Hybrid Gen3','Chevrolet Opala Stock Cars 1986','Alpine A110 GT4 Evo','Formula Vee Gen2'): print('  ',x[3],x[1],'kg, ate',x[2])
