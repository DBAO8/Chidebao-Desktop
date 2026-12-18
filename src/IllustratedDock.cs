using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace GlassBoard {
    // Only entries in the desktop dock are painted here. Keep its button,
    // shell target and all rearrangement, menu and hover behavior intact.
    internal static class IllustratedDock {
        static readonly string Wallpaper = System.Reflection.Assembly.GetExecutingAssembly().Location;
        static readonly string Library = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"迟德宝软件库.exe");
        internal static bool Shared(string path){
            return String.Equals(path,Library,StringComparison.OrdinalIgnoreCase)||String.Equals(path,Wallpaper,StringComparison.OrdinalIgnoreCase);
        }
        static readonly Brush Ink = Paint("#080704"), Paper = Paint("#FFF9E7");
        static readonly DrawingImage[] Art = { Make(0), Make(1), Make(2), Make(3), Make(4) };
        static SolidColorBrush Paint(string s) { return new SolidColorBrush((Color)ColorConverter.ConvertFromString(s)); }
        static Pen Edge(double width) { return new Pen(Ink,width){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round}; }
        static void Draw(DrawingContext ctx, Brush fill, double w, string path) {
            ctx.DrawGeometry(fill, w==0?null:Edge(w), Geometry.Parse(path));
        }
        public static FrameworkElement Create(string key, Entry entry, double size, int style) {
            int i;
            if (style!=0) return null;
            if(key==DockLayoutRules.Apps) i=0;
            else if(key==DockLayoutRules.Computer) i=1;
            else if(key==DockLayoutRules.Settings) i=4;
            else if(entry!=null && String.Equals(entry.Path,Library,StringComparison.OrdinalIgnoreCase))i=2;
            else if(entry!=null && String.Equals(entry.Path,Wallpaper,StringComparison.OrdinalIgnoreCase))i=3;
            else return null;
            return new Image{Width=size, Height=size, Source=Art[i], Stretch=Stretch.Uniform};
        }
        static DrawingImage Make(int i) {
            var g=new DrawingGroup();
            using(var d=g.Open()){
                d.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,120,120));
                var yellow=new LinearGradientBrush();
                yellow.StartPoint=new Point(.3,0);yellow.EndPoint=new Point(.64,1);
                yellow.GradientStops.Add(new GradientStop(Color.FromRgb(255,215,58),0));
                yellow.GradientStops.Add(new GradientStop(Color.FromRgb(255,195,21),.45));
                yellow.GradientStops.Add(new GradientStop(Color.FromRgb(255,208,40),.82));
                yellow.GradientStops.Add(new GradientStop(Color.FromRgb(255,183,9),1));
                Draw(d,yellow,4.8,"M34,3.6 C48,2.2 79,2.5 89,4 Q114.8,5.5 116.2,31 C117.4,46 117.8,72 116.5,87 Q115.7,114.9 87,116.4 C74,117.2 47,117.2 32,116.4 Q4.5,115.9 3.4,88 C2.4,68 2.3,48 3.7,32 Q4.4,5.7 34,3.6 Z");
                Draw(d,Paint("#FFFFCE"),0,"M8,38 Q8,14 34,9 Q27,12 24,17 Q13,23 8,38 M10,44 Q10,32 17,30 Z");
                Draw(d,Paint("#EF8A04"),0,"M82,113 Q106,105 112,83 Q114,107 96,111 Z");
                Draw(d,Ink,0,"M13,25 Q13,20 20,16 Q23,15 20,19 Z M21,16 Q23,11 27,13 Q26,16 21,16 M94,108 Q97,103 102,102 Q101,106 94,108 M102,101 Q105,95 107,96 Q106,100 102,101");
                if(i==0) {
                    for(int y=0;y<3;y++) for(int x=0;x<3;x++) {
                        var r=new Rect(22.5+x*26.7,27.5+y*24.7,20.8,20);
                        d.DrawRoundedRectangle(Paper,Edge(4.65),r,4.5,4.7);
                    }
                } else if(i==1) {
                    Draw(d,Paper,4.7,"M53,80 H68 V94 H76 Q81,94 81,99 V101 H39 Q38,94 44,94 H53Z");
                    d.DrawRoundedRectangle(Paper,Edge(4.8),new Rect(17.3,25,86,59),7.5,7.5);
                    Draw(d,new LinearGradientBrush(Color.FromRgb(102,194,219),Color.FromRgb(88,173,205),36),0,"M20,73 V33 Q20,27.5 25,27.5 H96 Q101,27.5 101,33 V73Z");
                    Draw(d,null,3.8,"M18,74 Q60,73.1 102,74");
                    Draw(d,Paint("#FFF9E8"),0,"M28,55 L44,36 Q46,34 55,36 L31,59 Q26,61 28,55");
                    Draw(d,Paint("#F3FFFD"),0,"M21.5,41 V34 Q21,28 27,28 H41 L35,31 H28 Q24,31 21.5,41");
                } else if(i==2) {
                    for(int j=2;j>=0;j--){
                        d.PushTransform(new TranslateTransform(5-j*2,19*j));
                        Draw(d,Paint("#F8B83E"),4.8,"M19,39 L99,31 L98,43 Q104,45 98,48 L63,65 L21,59 Q11,59 13,49 Q13,43 19,39Z");
                        Draw(d,Paper,4.15,"M19,39 Q11,40 13,52 Q14,58 20,58 L59,64 Q66,64 64,53 Q64,48 60,47 Z");
                        Draw(d,j==0?Paper:Paint("#EAA134"),3.8,"M61,48 L99,32 Q95,37 98,45 L62,64 Q66,55 61,48Z");
                        Draw(d,Paint("#579878"),3.95,"M17,39 L56,23 Q59,21 64,23 L99,30 Q103,31 98,33 L63,48 Z");
                        Draw(d,Paint("#D6BE95"),0,"M24,48 L53,52 L53,53 Z");
                        d.Pop();
                    }
                } else if(i==3) {
                    d.DrawRoundedRectangle(Paper,Edge(4.9),new Rect(17.2,27.5,85.7,66.3),6,6);
                    d.DrawEllipse(Paint("#FFC023"),Edge(4.3),new Point(81.5,47),10,10);
                    Draw(d,Paint("#FFF1A9"),0,"M75,46 Q74,41 81,40 L79,42 Q77,42 75,46Z");
                    Draw(d,Paint("#529D88"),4.35,"M18,81 L44,58 Q47,55 51,59 L67,75 L81,65 Q83,64 86,66 L103,80 V89 Q102,94 96,94 H24 Q18,94 18,88 Z");
                    Draw(d,null,2.9,"M67,75 L82,88");
                    Draw(d,Paint("#E1F8E7"),0,"M34,71 L46,60 L49,61 L39,72Z");
                    Draw(d,Ink,0,"M23,40 Q24,33 31,33 Z M32,33 L35,32 L34,34 L32,35 Z");
                } else {
                    Draw(d,Paper,5.6,"M52,21 Q60,19 69,21 L71,33 L77,37 L87,31 Q95,37 99,46 L89,52 L90,60 L101,64 Q101,73 96,80 L84,78 L78,85 L79,98 Q69,102 60,101 L57,90 L48,88 L39,95 Q31,91 26,83 L32,74 L30,69 L19,68 Q17,60 20,50 L31,49 L34,43 L27,34 Q32,28 41,25 L48,33 L51,31Z");
                    d.DrawEllipse(yellow,Edge(5.2),new Point(60,60),12.5,12.5);
                }
            }
            var img=new DrawingImage(g);img.Freeze();return img;
        }
    }
}
