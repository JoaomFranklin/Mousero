using System; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.IO; using System.Collections.Generic;
static class Gerar {
  static GraphicsPath Round(RectangleF r, float d) { var p=new GraphicsPath(); p.AddArc(r.X,r.Y,d,d,180,90); p.AddArc(r.Right-d,r.Y,d,d,270,90); p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90); p.AddArc(r.X,r.Bottom-d,d,d,90,90); p.CloseFigure(); return p; }
  static Color Mix(Color a, double k) { return Color.FromArgb((int)(a.R*k),(int)(a.G*k),(int)(a.B*k)); }
  static Bitmap Draw(int n, bool on) {
    Color main = on?Color.FromArgb(0,255,65):Color.FromArgb(135,150,140), head = on?Color.FromArgb(215,255,225):Color.FromArgb(200,210,204);
    int s = n*4; bool small = n<40;
    using (var big = new Bitmap(s,s,PixelFormat.Format32bppArgb)) {
      using (var g=Graphics.FromImage(big)) { g.SmoothingMode=SmoothingMode.AntiAlias; g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        float u=s/256f;
        using (var tile=Round(new RectangleF(0,0,s,s),112*u)) using (var b=new SolidBrush(Color.FromArgb(0,10,3))) g.FillPath(b,tile);
        float w=n<=20?22*u:small?18*u:12*u, mw=small?148*u:132*u, mh=small?208*u:196*u;
        var m=new RectangleF((s-mw)/2,(s-mh)/2,mw,mh);
        using (var p=Round(m,mw)) using (var pen=new Pen(main,w)) g.DrawPath(pen,p);
        float cy=n<=20?112*u:108*u, t=n<=20?16*u:small?14*u:9*u, cx=s/2f;
        using (var pen=new Pen(main,t)) { g.DrawLine(pen,m.X,cy,m.Right,cy); if (n<=20) g.DrawLine(pen,cx,m.Y,cx,cy); }
        if (n>20) { float ww=small?28*u:22*u, wh=small?46*u:44*u, wy=small?48*u:50*u, gap=small?10*u:9*u;
          using (var p=Round(new RectangleF(cx-ww/2-gap,wy-gap,ww+2*gap,wh+2*gap),ww+2*gap)) using (var b=new SolidBrush(Color.FromArgb(0,10,3))) g.FillPath(b,p);
          using (var p=Round(new RectangleF(cx-ww/2,wy,ww,wh),ww)) using (var b=new SolidBrush(main)) g.FillPath(b,p); }
        if (n<64) { int c=n<=20?2:3; float bw=n<=20?32*u:n<40?24*u:22*u, step=n<=20?40*u:n<40?32*u:30*u, y=n<=20?132*u:n<40?126*u:122*u;
          for(int i=0;i<c;i++) using(var b=new SolidBrush(i==c-1?head:Mix(main,c==2?.55:.4+.3*i))) g.FillRectangle(b,cx-bw/2,y+i*step,bw,bw*.9f);
        } else { string col="ｱﾅﾓ"; double[] k={.4,.75,1};
          using (var f=new Font("MS Gothic",36*u,FontStyle.Bold,GraphicsUnit.Pixel)) using (var sf=new StringFormat(StringFormat.GenericTypographic){Alignment=StringAlignment.Center})
          for(int i=0;i<3;i++) using(var b=new SolidBrush(i==2?head:Mix(main,k[i]))) g.DrawString(col[i].ToString(),f,b,cx,(116+i*32)*u,sf);
        }
      }
      var o=new Bitmap(n,n,PixelFormat.Format32bppArgb); using(var g=Graphics.FromImage(o)){ g.InterpolationMode=InterpolationMode.HighQualityBicubic; g.PixelOffsetMode=PixelOffsetMode.HighQuality; using(var a=new ImageAttributes()){a.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(big,new Rectangle(0,0,n,n),0,0,s,s,GraphicsUnit.Pixel,a);} } return o;
    } }
  static byte[] Dib(Bitmap b) { int n=b.Width; var m=new MemoryStream(); var w=new BinaryWriter(m); w.Write(40);w.Write(n);w.Write(n*2);w.Write((short)1);w.Write((short)32);for(int i=0;i<6;i++)w.Write(0);
    for(int y=n-1;y>=0;y--)for(int x=0;x<n;x++)w.Write(b.GetPixel(x,y).ToArgb()); w.Write(new byte[(n+31)/32*4*n]); return m.ToArray(); }
  static void Ico(string path,bool on) { int[] z=on?new[]{16,20,24,32,40,48,64,128,256}:new[]{16,20,24,32}; /* o cinza só aparece na bandeja */ var d=new List<byte[]>();
    foreach(int n in z) using(var b=Draw(n,on)) { if(n>=128){var m=new MemoryStream();b.Save(m,ImageFormat.Png);d.Add(m.ToArray());} else d.Add(Dib(b)); }
    using(var w=new BinaryWriter(File.Create(path))){ w.Write((short)0);w.Write((short)1);w.Write((short)z.Length); int off=6+16*z.Length;
      for(int i=0;i<z.Length;i++){w.Write((byte)z[i]);w.Write((byte)z[i]);w.Write((short)0);w.Write((short)1);w.Write((short)32);w.Write(d[i].Length);w.Write(off);off+=d[i].Length;} foreach(var x in d)w.Write(x);} }
  static void Main(string[] a) { Ico(a[0]+"/mousero.ico",true); Ico(a[0]+"/mousero-parado.ico",false);
    using(var p=new Bitmap(900,560)) using(var g=Graphics.FromImage(p)) { g.Clear(Color.FromArgb(60,60,66)); g.FillRectangle(Brushes.White,0,280,900,280); g.InterpolationMode=InterpolationMode.NearestNeighbor; g.PixelOffsetMode=PixelOffsetMode.Half;
      for(int r=0;r<2;r++){ int y=12+r*280; g.DrawImage(Draw(256,r==0),12,y,256,256); g.DrawImage(Draw(48,r==0),280,y,144,144); g.DrawImage(Draw(32,r==0),436,y,160,160); g.DrawImage(Draw(16,r==0),610,y,128,128); g.DrawImage(Draw(48,r==0),280,y+190,48,48); g.DrawImage(Draw(32,r==0),350,y+190,32,32); g.DrawImage(Draw(24,r==0),400,y+190,24,24); g.DrawImage(Draw(16,r==0),440,y+190,16,16);} p.Save(a[0]+"/previa.png"); } }
}
