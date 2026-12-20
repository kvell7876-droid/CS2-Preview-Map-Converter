using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Reflection;
using System.Threading.Tasks;
using System.Diagnostics;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

namespace PreviewConverter {
internal class Ui {
    internal Window win;
    TextBox input,suffix,folder;
    TextBlock ghost,status;
    ComboBox pick;
    Button build;
    ProgressBar bar;
    Vpk archive;
    bool busy;
    string maps,completed;
    DispatcherTimer timer=new DispatcherTimer();
    T El<T>(string name) where T:class{return win.FindName(name) as T;}
    static SolidColorBrush ColorOf(string hex){return new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));}
    static string DefaultMaps(){
        string tail=@"steamapps\common\Counter-Strike Global Offensive\game\csgo\maps";
        string steam=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam");
        if(!string.IsNullOrEmpty(steam)&&Directory.Exists(Path.Combine(steam,tail)))return Path.GetFullPath(Path.Combine(steam,tail));
        foreach(var drive in DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed))
            foreach(string sub in new[]{"SteamLibrary","Steam",@"Program Files (x86)\Steam"}){
                string p=Path.Combine(drive.Name,sub,tail);if(Directory.Exists(p))return p;
            }
        return "";
    }
    internal Ui(){
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Window.xaml"))win=(Window)XamlReader.Load(stream);
        win.Height=Math.Min(win.Height,SystemParameters.WorkArea.Height-12);
        win.Width=Math.Min(win.Width,SystemParameters.WorkArea.Width-12);
        var image=new System.Windows.Media.Imaging.BitmapImage();
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png")){
            image.BeginInit();image.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            image.StreamSource=stream;image.EndInit();image.Freeze();
        }
        El<Image>("Brand").Source=image;win.Icon=image;
        maps=DefaultMaps();
        input=El<TextBox>("SourcePath");suffix=El<TextBox>("Suffix");folder=El<TextBox>("Destination");
        ghost=El<TextBlock>("Ghost");status=El<TextBlock>("Status");
        build=El<Button>("Build");pick=El<ComboBox>("Pick");bar=El<ProgressBar>("Progress");
        folder.Text=maps;
        timer.Interval=TimeSpan.FromMilliseconds(320);timer.Tick+=(s,e)=>Inspect();
        input.TextChanged+=(s,e)=>{
            timer.Stop();archive=null;pick.ItemsSource=null;El<DockPanel>("Choices").Visibility=Visibility.Collapsed;
            suffix.Clear();El<TextBlock>("SourceHint").Visibility=input.Text.Length==0?Visibility.Visible:Visibility.Hidden;
            Refresh();
            if(input.Text.Trim().Length>0)timer.Start();
        };
        pick.SelectionChanged+=(s,e)=>{suffix.Clear();Refresh();};
        suffix.TextChanged+=(s,e)=>Refresh();folder.TextChanged+=(s,e)=>Refresh();
        El<Button>("Browse").Click+=(s,e)=>Browse(maps);
        El<Button>("Folder").Click+=(s,e)=>{
            using(var d=new Forms.FolderBrowserDialog{Description="Select the output folder",SelectedPath=folder.Text}){
                if(d.ShowDialog()==Forms.DialogResult.OK)folder.Text=d.SelectedPath;
            }
        };
        win.PreviewDragOver+=(s,e)=>{e.Effects=!busy&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
        win.PreviewDrop+=(s,e)=>{
            if(busy)return;
            var files=e.Data.GetData(DataFormats.FileDrop) as string[];
            if(files!=null&&files.Length>0)Choose(files[0]);e.Handled=true;
        };
        build.Click+=(s,e)=>Start();
        win.Closing+=(s,e)=>{if(busy){e.Cancel=true;MessageBox.Show(win,"Please wait for conversion to finish before closing.","CS2 Preview Map Converter");}};
        Refresh();
    }
    void Browse(string dir){
        var d=new OpenFileDialog{Title="Select a CS2 or Workshop map",Filter="CS2 maps (*.vpk)|*.vpk",CheckFileExists=true};
        if(Directory.Exists(dir))d.InitialDirectory=dir;
        if(d.ShowDialog(win)==true)Choose(d.FileName);
    }
    internal void Choose(string file){input.Text=file;input.CaretIndex=input.Text.Length;input.ScrollToEnd();Inspect();}
    void Inspect(){
        timer.Stop();
        try{
            archive=Vpk.Inspect(input.Text);
            pick.ItemsSource=archive.Names;pick.SelectedIndex=0;
            El<DockPanel>("Choices").Visibility=archive.Names.Length>1?Visibility.Visible:Visibility.Collapsed;
            Refresh();
        }catch(Exception e){archive=null;Refresh();Error(e);}
    }
    void Error(Exception e){
        status.Text=e.GetBaseException().Message;status.Foreground=ColorOf("#FFB183");
    }
    string Name(){return suffix.Text.Length==0?(string)pick.SelectedItem:suffix.Text;}
    string Dir(){return folder.Text.Trim().Trim('"');}
    void Refresh(){
        completed=null;build.Content="Create preview    →";build.IsEnabled=false;
        ghost.Text=pick.SelectedItem as string??"map_name";
        ghost.Visibility=suffix.Text.Length==0?Visibility.Visible:Visibility.Hidden;
        status.Foreground=ColorOf("#EFF5F7");
        if(archive==null||pick.SelectedItem==null){status.Text=input.Text.Length==0?"Choose a map":"Reading map index…";return;}
        try{
            var output=Vpk.Target(Dir(),Name());
            status.Text=Path.GetFileName(output);build.IsEnabled=true;
        }catch(Exception ex){Error(ex);}
    }
    void Start(){
        if(busy)return;
        if(completed!=null){Process.Start("explorer.exe","/select,\""+completed+"\"");return;}
        if(!build.IsEnabled)return;
        var selected=(string)pick.SelectedItem;string name=Name(),dir=Dir(),path=input.Text;
        busy=true;El<StackPanel>("Editor").IsEnabled=false;build.IsEnabled=false;bar.Value=0;bar.Visibility=Visibility.Visible;
        build.Content="Converting…";status.Text="Preparing";
        var ui=TaskScheduler.FromCurrentSynchronizationContext();
        Task.Run(()=>Vpk.Inspect(path).Build(selected,name,dir,(pct,msg)=>win.Dispatcher.BeginInvoke(new Action(()=>{
            if(!busy)return;bar.Value=pct;status.Text=msg;build.Content=pct+" %";
        })))).ContinueWith(task=>{
            busy=false;El<StackPanel>("Editor").IsEnabled=true;bar.Visibility=Visibility.Collapsed;
            Refresh();
            if(task.IsFaulted){Error(task.Exception);return;}
            completed=task.Result;build.Content="Show in folder";build.IsEnabled=true;
            status.Text="Created   ·   "+Path.GetFileName(completed);status.Foreground=ColorOf("#79F0C3");
        },ui);
    }
    [STAThread] static void Main(string[] args){
        try{
            System.Threading.Thread.CurrentThread.CurrentUICulture=System.Globalization.CultureInfo.GetCultureInfo("en-US");var app=new Application();var view=new Ui();
            if(args.Length==1&&File.Exists(args[0]))view.Choose(args[0]);
            app.Run(view.win);
        }catch(Exception e){MessageBox.Show(e.GetBaseException().Message,"CS2 Preview Map Converter");}
    }
}
}

