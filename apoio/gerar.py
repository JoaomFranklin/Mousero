# Gera apoio.png e apoio.txt. Uso: echo CHAVE | python gerar.py PASTA_DAS_LIBS PASTA_DE_SAIDA
# Libs: segno e opencv-python-headless
import sys, base64; sys.path.insert(0,sys.argv[1])
import segno, cv2
key=sys.stdin.read().strip()
f=lambda i,v:"%s%02d%s"%(i,len(v),v)
p=f("00","01")+f("26",f("00","br.gov.bcb.pix")+f("01",key))+f("52","0000")+f("53","986")+f("58","BR")+f("59","MOUSERO")+f("60","BRASIL")+f("62",f("05","***"))+"6304"
crc=0xFFFF
for b in p.encode():
    crc^=b<<8
    for _ in range(8): crc=((crc<<1)^0x1021)&0xFFFF if crc&0x8000 else (crc<<1)&0xFFFF
p+="%04X"%crc
segno.make(p,error="q",micro=False).save(sys.argv[2]+"/apoio.png",scale=10,border=4)
t,_,_=cv2.QRCodeDetector().detectAndDecode(cv2.imread(sys.argv[2]+"/apoio.png"))
print("QR lido de volta igual:",t==p,"tamanho",len(p))
c=0xFFFF
for b in b"123456789":
    c^=b<<8
    for _ in range(8): c=((c<<1)^0x1021)&0xFFFF if c&0x8000 else (c<<1)&0xFFFF
print("CRC de referencia ok:",c==0x29B1)
open(sys.argv[2]+"/apoio.txt","w").write(base64.b64encode(p.encode()).decode())
