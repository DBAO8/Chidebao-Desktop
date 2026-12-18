using System;using System.Diagnostics;using System.Windows;using System.Windows.Controls;using System.Windows.Media;
namespace GlassBoard {
    public partial class Controller {
        public const string RepositoryUrl=PersonalLinks.Profile+"/Chidebao-Desktop";
        static Version CurrentVersion{get{return System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;}}
        public static void OpenRepository(){try{Process.Start(new ProcessStartInfo(RepositoryUrl){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(ex.Message,"无法打开 GitHub");}}
        public static void CopyProfileUrl(){try{Clipboard.SetText(RepositoryUrl);}catch(Exception ex){MessageBox.Show(ex.Message,"复制 GitHub 地址失败");}}
        void BuildUpdateSettings(StackPanel panel,Window owner){
            panel.Children.Add(Studio.T("迟德宝桌面  ·  v"+CurrentVersion.ToString(3),17,Studio.White,true));
            var intro=Studio.T("迟德宝桌面 · GitHub 项目主页",13,Studio.Mute);Studio.Gap(intro,0,7);panel.Children.Add(intro);
            var address=new TextBox{Text=RepositoryUrl,IsReadOnly=true,Margin=new Thickness(0,7,0,7),MinHeight=34,VerticalContentAlignment=VerticalAlignment.Center};
            address.GotKeyboardFocus+=(s,e)=>address.SelectAll();panel.Children.Add(address);
            var links=new WrapPanel{Margin=new Thickness(0,0,0,10)};var open=Studio.Pill("打开 GitHub",OpenRepository,Studio.Lime,Studio.Ink);Studio.Gap(open,0,0,9);
            links.Children.Add(open);links.Children.Add(Studio.Pill("复制地址",CopyProfileUrl));panel.Children.Add(links);
        }
    }
}
