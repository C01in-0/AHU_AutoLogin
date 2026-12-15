using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

class Check {
    static void Expect(bool ok, string why) { if (!ok) throw new Exception(why); }

    static void Preview(Window window, string name) {
        var root = (FrameworkElement)window.Content;
        root.Measure(new Size(430, double.PositiveInfinity));
        root.Arrange(new Rect(0, 0, 430, root.DesiredSize.Height));
        root.UpdateLayout();
        var image = new RenderTargetBitmap(860,(int)root.ActualHeight*2,192,192,PixelFormats.Pbgra32);
        image.Render(root);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using (var stream = File.Create(Path.Combine("build",name+".png"))) png.Save(stream);
    }

    [STAThread]
    static int Main() {
        var current = System.Reflection.Assembly.GetExecutingAssembly().Location;
        if (Path.GetFileName(current) == "login.exe") return 5;
        System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var folder = Path.Combine("build",Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try {
            dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            service.Connect();
            dynamic definition = service.NewTask(0);
            definition.Actions.Create(0).Path = @"C:\测试\login.exe";
            Expect(Setup.ProgramPath(definition) == @"C:\测试\login.exe", "Task path");
            var file = Path.Combine(folder,".env");
            var exe = Path.GetFullPath(Path.Combine(folder,"login.exe"));
            var ui = new Setup(Path.GetFullPath(folder));
            ui.Load(null);
            Window w = ui.window;
            var user = (TextBox)w.FindName("Account");
            var pass = (PasswordBox)w.FindName("Password");
            var auto = (ToggleButton)w.FindName("Auto");
            var msg = (TextBlock)w.FindName("Status");
            Expect(auto.IsChecked == true, "Fresh install should enable automatic login");
            Preview(w, "setup");
            ui.Apply().Wait();
            Expect(!File.Exists(file) && msg.Text.Contains("账号"), "Blank account");
            File.WriteAllText(file,"# sample\r\nCAMPUS_ACCOUNT=student@example\r\nCAMPUS_PASSWORD=synthetic\r\nCUSTOM=kept\r\n");
            ui.Load(exe);
            Expect(user.Text == "student@example" && pass.Password == "", "Saved password must not be displayed");
            user.Text = "new@example";
            ui.Apply().Wait();
            Expect(msg.Text.Contains("密码") && File.ReadAllText(file).Contains("student@example"),"Changed account requires new password");
            pass.Password = "demo#$1=&中文";
            var eye = (ToggleButton)w.FindName("Reveal");
            eye.IsChecked = true;
            eye.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Expect(((TextBox)w.FindName("Plain")).Text == pass.Password,"Reveal typed text");
            eye.IsChecked = false;
            eye.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Expect(pass.Password == "demo#$1=&中文","Mask typed text");
            Setup.Save(file,file,user.Text,pass.Password);
            var result = File.ReadAllText(file);
            Expect(result.Contains("CAMPUS_PASSWORD=demo#$1=&中文\r\nCUSTOM=kept") && result.StartsWith("# sample"),"Preserve config");
            var copy = Path.Combine(folder,"migrated.env");
            Setup.Save(file,copy,user.Text,"");
            Expect(File.ReadAllText(copy) == result,"Preserve saved password during migration");
            File.Delete(copy);
            ui.Load(exe);
            pass.Clear();
            Preview(w, "saved");
            File.Copy(current,exe);
            var connection = ui.Apply();
            while (!connection.IsCompleted) Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background, new Action(() => {}));
            connection.GetAwaiter().GetResult();
            Expect(msg.Text.Contains("认证被拒绝") && ((Button)w.FindName("Connect")).IsEnabled, "Rejected connection");
            Expect(File.ReadAllText(file) == result, "Reconnecting should keep the stored password");
            Console.WriteLine("Setup: inputs, saved credentials and configuration migration passed");
            return 0;
        } catch (Exception e) {
            Console.Error.WriteLine(e);
            return 1;
        } finally {
            File.Delete(Path.Combine(folder,"login.exe"));
            File.Delete(Path.Combine(folder,".env"));
            Directory.Delete(folder);
        }
    }
}
