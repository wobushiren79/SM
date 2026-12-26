param([string]$Character,[string]$Palette,[string]$Eye,[string]$OtherEye)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$refs=[AppDomain]::CurrentDomain.GetAssemblies() | Where-Object { $_.GetName().Name -match '^(System.Drawing|System.Private.Windows|System.Windows|System.ComponentModel.Primitives|Microsoft.Win32.SystemEvents)' } | ForEach-Object {$_.Location}
$src=@'
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
public static class CastIllustrator {
 #region 图集绘制
 static Graphics g;
 static string id, left, right;
 static string[] palette;
 /// <summary>按比例混合颜色。</summary>
 static string Mix(string a,string b,float t) {
   Color x=C(a), y=C(b);
   return $"{(int)(x.R+(y.R-x.R)*t):X2}{(int)(x.G+(y.G-x.G)*t):X2}{(int)(x.B+(y.B-x.B)*t):X2}";
 }
 /// <summary>取 sRGB 颜色。</summary>
 static Color C(string h){return ColorTranslator.FromHtml("#"+h);}
 /// <summary>绘制椭圆。</summary>
 static void Fill(string col, float x,float y,float w,float h) {using(var br=new SolidBrush(C(col)))g.FillEllipse(br,x-w/2,y-h/2,w,h);}
 /// <summary>绘制圆角线或贝塞尔曲线。</summary>
 static void Line(string col,float size,params float[] xy) {
  using(var pen=new Pen(C(col),size)){
   pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
   PointF[] pts=new PointF[xy.Length/2];for(int i=0;i<pts.Length;i++)pts[i]=new PointF(xy[2*i],xy[2*i+1]);
   if(pts.Length==4)g.DrawBeziers(pen,pts);else g.DrawLines(pen,pts);
  }
 }
 /// <summary>填充轮廓。</summary>
 static void Poly(string col,params float[] xy) {
  var pts=new PointF[xy.Length/2];for(int i=0;i<pts.Length;i++)pts[i]=new PointF(xy[2*i],xy[2*i+1]);
  using(var br=new SolidBrush(C(col)))g.FillPolygon(br,pts);
 }
 const string Ink="252038", Lip="AB5967", Mouth="853A55", Pink="FB8E94";
 /// <summary>绘制单侧彩色眼睛与面颊。</summary>
 static void Eye(int index,bool mirror){
  string eye=mirror?right:left;
  bool happy=index==1 || (index==15 && mirror);
  bool effort=index==3 || index==13;
  bool sleep=index>=4 && index<=7;
  bool dazed=index>=8 && index<=11;
  bool focus=index==2;
  float lid=id=="GLM"?.77f:id=="Claude"?.86f:id=="Grok"?1.03f:id=="Qwen"?.96f:id=="Kimi"?1.01f:.97f;
  float widen=id=="Gemini"?1.03f:id=="Kimi"?1.04f:id=="Claude"?.955f:1f;
  bool shock=index==12;
  for(int k=20;k>=1;k--){float t=k/20f;int red=224-(int)(54*(1-t)*(1-t)),blue=204-(int)(39*(1-t)*(1-t));Fill("FF"+red.ToString("X2")+blue.ToString("X2"),202,359,233*t,107*t);}
  for(int i=0;i<3;i++)Line("F89E96",5,175+21*i,357,169+21*i,369);
  g.TranslateTransform(232,258);g.ScaleTransform(widen,lid);g.TranslateTransform(-232,-258);
  if(!sleep && !dazed && !effort && !happy) {
    float angle=id=="Claude"?9:id=="GLM"?4:id=="Kimi"?-6:id=="GPT"?-3:id=="Grok"?5:0;
    g.TranslateTransform(232,258);g.RotateTransform(angle);g.TranslateTransform(-232,-258);
  }
  if(focus)Line("392847",14,166,142,200,133,253,155,313,177);
  else if(effort||dazed||shock)Line("4E344D",10,176,165,226,145,263,139,291,114);
  else Line("51364B",10,190,152,212,135,270,127,311,143);
  if(happy){
    Line("784158",10,161,266,192,194,269,180,317,241);
    Line(Ink,24,156,289,198,220,259,206,312,265);
    Poly(Ink,183,253,133,249,168,279);
    Poly(Ink,195,239,156,220,175,256);
  } else if(effort){
    Line(Ink,23,177,203,298,261,169,296);Poly(Ink,186,222,135,177,211,207);
    if(index==13){Fill("6BC6F4",171,315,72,40);Fill("E2FFFF",161,310,31,13); Fill("79BFFF",126,342,23,21);}
  } else if(sleep){
    float y=258+(index-4)*4;
    Line("CD868B",6,176,y-28,203,y-9,258,y+6,307,y-14);
    Line(Ink,20,158,y-8,183,y+22,246,y+53,312,y);
    Poly(Ink,198,y+4,145,y+2,121,y-19,152,y+27,194,y+23);
    Poly(Ink,212,y+21,169,y+55,186,y+16);
  } else if(dazed){
    Fill("FAF2F5",232,259,156,150);Fill(Mix(eye,"FFFFFF",.79f),232,260,138,131);
    Line(Ink,19,151,258,151,165,290,151,312,234);Poly(Ink,178,217,124,193,162,233);
    float phi=(index-8)*1.5707963f;PointF[] p=new PointF[88];
    for(int k=0;k<p.Length;k++){float r=3+k*.71f;double a=phi+k*.135;p[k]=new PointF(232+r*(float)Math.Cos(a),261+r*(float)Math.Sin(a));}
    using(var pen=new Pen(C(Mix(eye,Ink,.47f)),16)){pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLines(pen,p);}
    float h=(index%2)*9;Poly(palette[9],138,269+h,146,288+h,164,295+h,146,303+h,138,325+h,131,303+h,112,295+h,131,288+h);
  } else {
    int y=shock?162:focus?195:187;
    var state=g.Save();
    using(var path=new GraphicsPath()){
     if(focus)path.AddBezier(150,211,185,168,259,212,318,242);
     else path.AddBezier(148,y+53,160,y-27,291,y-29,315,y+36);
     path.AddBezier(315,focus?242:y+36,339,383,139,366,148,y+53);
     path.CloseFigure();g.SetClip(path);
     using(var white=new LinearGradientBrush(new Rectangle(130,150,200,175),C("9A8AAB"),C("FFF3EF"),90f))g.FillRectangle(white,130,150,210,193);
     float px=focus?253:shock?238:241; float cy=shock?240:248;
     float w=shock?93:id=="Claude"?106:id=="GLM"?112:121;
     Fill(Mix(eye,Ink,.61f),px,cy,w,180);
     using(var iris=new LinearGradientBrush(new Rectangle(0,180,330,161),C("141731"),C("A2E7FF"),90f)){
       var cb=new ColorBlend();cb.Colors=new[]{C(Mix(eye,"0C0820",.81f)),C(Mix(eye,Ink,.28f)),C(Mix(eye,"FFF7F0",.14f)),C(Mix(eye,"FFFFED",.75f))};cb.Positions=new[]{0f,.5f,.81f,1f};iris.InterpolationColors=cb;
       g.FillEllipse(iris,px-w/2+8,cy-85,w-16,170);
     }
     Fill(Mix(eye,"19132A",.57f),px,cy-26,shock?43:id=="GPT"?30:54,127);
     Line(Mix(eye,"FFFFFF",.76f),8,px-28,cy+56,px-18,cy+63,px+14,cy+69,px+28,cy+50);
     float l=focus?237:shock?202:221;
     if(id=="Claude")Star(px+16,l+9,18,"FFF2CC",7);
     else if(id=="GPT")Star(px+13,l+7,19,"FEF0FF");
     else Fill("F8FBFF",px+14,l,id=="GLM"?19:31,id=="GLM"?13:21);
     Fill("DAEBFF",px-21,l+22,10,10);
     if(id=="Kimi"){Fill("FFF8DD",px-16,276,24,26);Fill(eye,px-11,273,21,21);}
     if(index==14||index==15||id=="Gemini")Poly("FFFBE2",px-21,254,px-16,269,px-3,274,px-16,279,px-21,295,px-26,279,px-38,274,px-26,269);
    }g.Restore(state);
    if(focus) {
     Line(Ink,24,152,244,145,145,249,211,313,237);
     Poly(Ink,201,186,125,162,152,205,180,206);
    } else {
     Line(Ink,24,151,y+70,133,y-4,274,y-22,311,y+31);
     Line("583749",6,186,y-10,223,y-22,263,y-25,302,y-7);
     Poly(Ink,202,y+8,131,y,160,y+36,182,y+34);
     Poly(Ink,206,y+6,174,y-19,184,y+14);
    }
  }
 }
 /// <summary>根据帧序号绘制完整表情。</summary>
 static void Face(int i) {
  var state=g.Save();Eye(i,false);g.Restore(state);state=g.Save();g.TranslateTransform(768,0);g.ScaleTransform(-1,1);Eye(i,true);g.Restore(state);
  if(i==-1 && (id=="GPT"||id=="GLM"||id=="Claude")) {
    if(id=="Claude")Line("A76962",8,359,381,377,395,398,395,410,381);
    else Line("AD7973",7,365,392,379,387,391,387,404,392);
  }
  else if(i==0||i==14){Line(Lip,8,350,389,359,403,376,398,384,389);Line(Lip,8,384,389,392,398,411,403,419,389);}
  else if(i==1||i==15||i==-1){
    int width=id=="Grok"?112:id=="Gemini"?92:77;
    Fill(Mouth,384,384,width,65);Fill(Pink,384,397,width*.8f,33);
    Line("FFE0CC",22,321,344,366,362,406,362,447,344);
    if(id=="Grok"){Poly("FFF8F2",341,361,360,365,352,381);Poly("FFF8F2",409,365,428,361,416,381);}
  }
  else if(i==2){Line("924955",10,346,393,366,379,404,379,423,393);}
  else if(i==3){Line(Lip,10,343,394,366,381,384,396);Line(Lip,10,384,396,402,381,425,394);}
  else if(i>=4&&i<8){float z=(i-4)*7;Fill(Mouth,384,390,25+z,12+z*1.65f);Fill(Pink,384,394+z*.42f,16+z,5+z*.55f);}
  else if(i>=8&&i<=11){Line(Lip,10,329,389,343,384,358,397,375,383,392,399,409,384,426,397);}
  else{float h=i==13?76:57;Fill(Mouth,384,389,h,h);Fill(Pink,384,402,h*.69f,h*.42f);}
 }

 /// <summary>绘制刺绣星芒。</summary>
 static void Star(float x,float y,float r,string color,int count=4) {
  var xy=new float[4*count];
  for(int j=0;j<2*count;++j){
   double a=j*Math.PI/count;float v=j%2==0?r:r*.4f;
   xy[2*j]=x+(float)Math.Sin(a)*v;xy[2*j+1]=y+(float)Math.Cos(a)*v;
  }
  Poly(color,xy);
 }
 /// <summary>填充矩形。</summary>
 static void Box(string color,float x,float y,float w,float h) {
   using(var br=new SolidBrush(C(color)))g.FillRectangle(br,x,y,w,h);
 }
 /// <summary>绘制衣饰、发丝渐变与色板。</summary>
 static void Clothes() {
   string main=palette[6],edge=palette[7],accent=palette[8],gold=palette[9],white=palette[10],ink=palette[11];
   string dark=Mix(main,ink,.19f);
   Box(main,0,512,768,512);
   // 胸衣投影中心 (195, 1024 - 318)，领口、搭襟、束腰与扣子。
   bool maid=id=="GLM"||id=="Kimi";
   string contrast=maid?edge:id=="GPT"?edge:gold;
   string bib=id=="Claude"?edge:id=="Qwen"?white:main;
   Box(bib,110,515,170,197);
   for(int side=0;side<2;side++) {
     var save=g.Save();if(side==1){g.TranslateTransform(390,0);g.ScaleTransform(-1,1);}
     Poly(white,12,515,183,515,195,576,136,652,92,585,55,606);
     Line(contrast,6,55,606,93,588,137,646,195,582);
     if(maid)for(int k=0;k<8;k++)Fill(white,107-3*k,545+k*18,34,33);
     Line(gold,5,120,522,124,593,159,594,194,602);
     Poly(accent,193,565,129,535,121,590,194,579,155,641,181,633);
     g.Restore(save);
   }
   Fill(gold,195,573,46,46);Fill(accent,195,573,31,31);Star(195,573,13,white);
   for(int j=0;j<3;j++){Fill(gold,195,612+j*25,14,14);Fill(white,193,611+j*25,6,6);}
   Box(id=="Claude"?edge:accent,0,682,388,29);Line(gold,4,0,686,388,686);
   // 鞋面与鞋扣。左右脚的 UV 各自以脚骨横坐标为中心。
   Box(id=="Qwen"?main:id=="Gemini"?accent:main,390,512,378,203);
   for(int i=0;i<2;i++){
      float x=i==0?486:662;Line(ink,10,x-75,682,x+75,682);Line(edge,8,x-77,657,x+77,657);
      if(id=="GLM"||id=="Qwen"||id=="Kimi"){
        Poly(ink,x,658,x-43,632,x-46,672,x,662,x+44,672,x+43,632);
        Fill(gold,x,657,20,18);Star(x,657,9,white);
      }else{
        Fill(gold,x,657,35,34);Fill(accent,x,657,24,23);Star(x,657,11,white,id=="Claude"?8:4);
      }
   }
   Box(dark,0,716,768,308);
   // 双侧褶裥、金线滚边、刺绣与中央片，按裙型调整下缘的高度。
   int hem=id=="Claude"?1014:id=="Gemini"?916:id=="GPT"?908:id=="Grok"?923:id=="Kimi"?949:id=="Qwen"?946:962;
   bool longPanel=id=="GLM"||id=="Kimi"||id=="Qwen";
   for(int side=0;side<2;side++) {
      var save=g.Save();if(side==1){g.TranslateTransform(768,0);g.ScaleTransform(-1,1);}
      string sideFabric=id=="Claude"?edge:main;
      Poly(sideFabric,0,716,384,716,384,1024,0,1024);
      for(int j=0;j<5;j++){
         int x=61+j*69;
         Poly(Mix(sideFabric,ink,.13f),x,1019,x+21,1019,238+j*29,716);
      }
      Poly(id=="Claude"?accent:Mix(main,accent,.56f),117,1020,241,1020,330,717,279,717);
      Line(gold,4,112,1024,278,718);
      Poly(longPanel?white:id=="Grok"?main:id=="Claude"?white:id=="Gemini"?accent:edge,
        id=="GLM"?141:207,1024,384,1024,384,717,330,717);
      Line(contrast,7,id=="GLM"?141:207,1024,331,717);
      if(id=="GLM"){
         for(int i=0;i<10;i++)Fill(white,324-i*18,730+i*27,39,57);
         Line("B3AFD2",5,342,737,301,836,258,929,238,942);
         for(int i=0;i<8;i++)Fill(white,233+i*21,943,32,42);
      }
      if(id=="Qwen"||id=="GPT")for(int k=0;k<4;k++) {
          int x=244+k*28; Line(gold,3,x,hem-15,x+14,hem-32,x+27,hem-15);
      }
      Line(gold,5,14,hem-25,112,hem-9,231,hem-19,384,hem-17);
      Line(id=="Grok"?edge:contrast,10,12,hem-11,159,hem-3,269,hem-9,384,hem-5);
      if(id=="Claude"||id=="Grok"){
          for(int j=0;j<12;j++)Star(57+j*29,hem-33,6,gold);
      }
      if(id=="GPT"){
          for(int j=0;j<9;j++)Fill(white,111+j*24,hem-5,32,19);
          Line(white,10,317,730,281,782,258,888,151,942);
      }
      int rays=id=="Claude"?10:id=="Qwen"?6:id=="GPT"?5:4;
      foreach(int x in new int[]{145,216,310}) Star(x,hem-46-(x==216?22:0),x==216?27:17,gold,rays);
      if(id=="Kimi"||id=="Gemini"||id=="Grok") {
         Line(gold,4,48,782,196,928,284,823,384,754);
         Star(220,847,22,white);Star(154,844,10,gold);
      }
      g.Restore(save);
   }
   Box(id=="Claude"?edge:accent,0,717,768,30);
   Line(gold,5,0,743,768,743);Fill(gold,384,736,58,53);Fill(accent,384,737,39,38);
   Star(384,737,17,white,id=="Claude"?9:4);
   if(id=="GLM"){
      Poly(accent,384,743,332,714,330,775,384,752,439,775,435,714);
      Fill(gold,384,744,28,28);Fill(edge,384,744,18,18);
   }
   // 发色从根部到发梢连续变化，其余色块位于各自的安全区内。
   for(int i=0;i<palette.Length;i++) {
     int x=768+(i%4)*64, y=896-(i/4)*128;
     string c=palette[i];Box(c,x,y,64,128);
     if(i<1||i>5)continue;
     string end=i==4?c:Mix(palette[4],c,i==3?.35f:.05f);
     for(int j=0;j<128;j++){
       float a=Math.Clamp((j-47)/66f,0f,1f); a=a*a*(3-2*a);
       string s=Mix(c,end,a);
       s=Mix(s,"FFFFFD",Math.Max(0,1-Math.Abs(j-36)/7f)*.19f);
       Box(s,x,y+j,64,1);
     }
   }
 }
 /// <summary>输出角色配色与独立表情图集。</summary>
 public static void Bake(string path,string name,string colors,string iris,string other) {
   id=name;palette=colors.Split(',');left=iris;right=other;
   foreach(bool full in new[]{true,false}){
     using(var bmp=new Bitmap(1024,1024)){
      using(g=Graphics.FromImage(bmp)){
        g.Clear(C("FFE0CC"));g.SmoothingMode=SmoothingMode.AntiAlias;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        if(full){Face(-1);Clothes();}
        else for(int i=0;i<16;i++){g.ResetTransform();g.TranslateTransform((i%4)*256,(i/4)*256);g.ScaleTransform(1f/3f,.5f);Face(i);}
      }
      bmp.Save(System.IO.Path.Combine(path,full?$"{name}_Albedo.png":$"{name}Faces.png"),ImageFormat.Png);
     }
   }
 }
 #endregion
}
'@
Add-Type -TypeDefinition $src -ReferencedAssemblies $refs
$target=Join-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) "ArtSource/$Character-Game"
[CastIllustrator]::Bake($target,$Character,$Palette,$Eye,$OtherEye)
