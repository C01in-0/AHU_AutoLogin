using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

[assembly: AssemblyTitle("安大校园网设置")]
[assembly: AssemblyCompany("Colin")]
[assembly: AssemblyCopyright("Copyright © Colin")]
[assembly: AssemblyProduct("AHU AutoLogin")]
[assembly: AssemblyVersion("1.3.0.0")]

internal sealed class Setup {
    readonly string folder;
    readonly string exe;
    readonly string config;
    internal readonly Window window;
    readonly TextBox account, plain;
    readonly PasswordBox password;
    readonly ToggleButton reveal, auto;
    readonly TextBlock status;
    readonly Button connect;
    string savedAccount, source;
    bool hasPassword, installed, previous, busy;

    [STAThread]
    static void Main() {
        try {
            var dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "程序文件");
            if (!File.Exists(Path.Combine(dir,"login.exe"))) {
                MessageBox.Show("请完整解压后再打开，保留旁边的“程序文件”文件夹。", "安大校园网");
                return;
            }
            var setup = new Setup(dir);
            setup.Load(FindInstallation());
            setup.window.ShowDialog();
        } catch (Exception) {
            MessageBox.Show("无法打开设置，请检查文件夹权限和 Windows 任务计划服务。","安大校园网");
        }
    }

    internal static string FindInstallation() {
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
        service.Connect();
        dynamic root = service.GetFolder(@"\");
        try {
            dynamic task = root.GetTask("AHU_AutoLogin");
            return ProgramPath(task.Definition);
        } catch (COMException e) {
            if ((uint)e.ErrorCode != 0x80070002) throw;
            return null;
        } catch (FileNotFoundException) { return null; }
    }

    internal static string ProgramPath(dynamic definition) {
        return ((string)definition.Actions[1].Path).Trim('"');
    }

    T Get<T>(string name) where T : class { return (T)window.FindName(name); }

    internal Setup(string dir) {
        folder = dir;
        exe = Path.Combine(dir, "login.exe");
        config = Path.Combine(dir, ".env");
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))
            window = (Window)XamlReader.Load(stream);
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ahu.png"))
            Get<Image>("Seal").Source = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        window.MaxHeight = SystemParameters.WorkArea.Height;
        account = Get<TextBox>("Account");
        password = Get<PasswordBox>("Password");
        plain = Get<TextBox>("Plain");
        reveal = Get<ToggleButton>("Reveal");
        auto = Get<ToggleButton>("Auto");
        status = Get<TextBlock>("Status");
        connect = Get<Button>("Connect");
        account.TextChanged += delegate { Refresh(); };
        password.PasswordChanged += delegate { Refresh(); };
        plain.TextChanged += delegate { Refresh(); };
        reveal.Click += delegate {
            bool show = reveal.IsChecked == true;
            if (show) plain.Text = password.Password;
            else { password.Password = plain.Text; plain.Clear(); }
            password.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
            plain.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (show) { plain.Focus(); plain.CaretIndex = plain.Text.Length; }
            else password.Focus();
            Refresh();
        };
        auto.Click += delegate { Refresh(); };
        connect.Click += async delegate { await Apply(); };
        window.Closing += (sender, e) => { e.Cancel = busy; };
    }

    internal void Load(string oldExe) {
        installed = String.Equals(exe, oldExe, StringComparison.OrdinalIgnoreCase);
        previous = !installed && !String.IsNullOrEmpty(oldExe);
        source = config;
        if (!File.Exists(config) && previous && Path.IsPathRooted(oldExe))
            source = Path.Combine(Path.GetDirectoryName(oldExe), ".env");
        savedAccount = "";
        hasPassword = false;
        if (File.Exists(source)) {
            foreach (var line in File.ReadLines(source)) {
                var parts = line.Split(new [] {'='}, 2);
                if (parts.Length != 2) continue;
                if (parts[0].Trim() == "CAMPUS_ACCOUNT") savedAccount = parts[1].Trim();
                if (parts[0].Trim() == "CAMPUS_PASSWORD") hasPassword = parts[1].Trim().Length > 0;
            }
        }
        account.Text = savedAccount;
        auto.IsChecked = installed || previous || !File.Exists(config);
        Refresh();
    }

    bool KeepPassword { get { return hasPassword && savedAccount.Length > 0 && account.Text.Trim() == savedAccount; } }
    bool Automatic { get { return auto.IsChecked == true; } }
    bool Disable { get { return !Automatic && (installed || previous); } }

    void Message(string text, string color) {
        status.Foreground = (Brush)new BrushConverter().ConvertFromString(color);
        status.Text = text;
    }

    void Refresh(bool keepStatus = false) {
        if (busy) return;
        Get<TextBlock>("AccountHint").Visibility = account.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
        var hint = Get<TextBlock>("PassHint");
        hint.Text = KeepPassword ? "已保存，留空沿用原密码" : "输入校园网密码";
        hint.Visibility = (reveal.IsChecked == true ? plain.Text.Length : password.Password.Length) == 0
            ? Visibility.Visible : Visibility.Hidden;
        Get<TextBlock>("AutoHint").Text = Automatic ? "开机或接入校园网时自动登录" :
            Disable ? "移除自动任务，保留已有账号设置" : "仅在手动点击时登录";
        connect.Content = Disable ? "关闭自动联网" : Automatic && !installed ?
            (previous ? "更新并连接" : "启用并连接") : "保存并连接";
        if (!keepStatus) Message(Disable ? "确认后生效，当前网络不会断开" : "登录设置保存在本机", "#58667C");
    }

    // Keep comments, custom network settings and existing credential values when unchanged.
    internal static void Save(string from, string to, string user, string pass) {
        string text = File.Exists(from) ? File.ReadAllText(from) : "CAMPUS_IP_PREFIXES=10.,172.16.,172.21.\r\n";
        var before = text;
        foreach (var pair in new [] { new { Key="CAMPUS_ACCOUNT", Value=user }, new { Key="CAMPUS_PASSWORD", Value=pass } }) {
            if (pair.Value.Length == 0) continue;
            var line = pair.Key + "=" + pair.Value;
            var pattern = new Regex(@"(?m)^[ \t]*" + pair.Key + @"[ \t]*=[^\r\n]*");
            if (pattern.IsMatch(text)) text = pattern.Replace(text, m => line);
            else text += (text.EndsWith("\n") ? "" : "\r\n") + line + "\r\n";
        }
        if (from == to && before == text) return;
        string temp = to + "." + Guid.NewGuid().ToString("N");
        try {
            File.WriteAllText(temp, text, new UTF8Encoding(false));
            if (File.Exists(to)) File.Replace(temp, to, null);
            else File.Move(temp, to);
        } finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    static int Run(string file, string args, string dir) {
        var start = new ProcessStartInfo(file,args) { WorkingDirectory=dir, UseShellExecute=false, CreateNoWindow=true };
        using (var proc = Process.Start(start)) {
            proc.WaitForExit();
            return proc.ExitCode;
        }
    }

    int ChangeTasks(bool enable) {
        string ps = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
        string script = enable ? "install.ps1" : "uninstall.ps1";
        return Run(ps, "-NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" +
            Path.Combine(folder, script) + "\"" + (enable ? " -SetupOnly" : ""), folder);
    }

    internal async Task Apply() {
        if (busy) return;
        string user = account.Text.Trim();
        string pass = (reveal.IsChecked == true ? plain.Text : password.Password).Trim();
        const string error = "#A13923";
        if (!Disable && (user == "" || (pass == "" && !KeepPassword))) {
            Message(user == "" ? "请填写校园网账号" : "请填写该账号的校园网密码", error);
            return;
        }
        if (Disable && MessageBox.Show(window, "关闭本机的自动联网任务？已有配置会保留，当前连接不受影响。",
                "关闭自动联网", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        busy = true;
        var form = Get<StackPanel>("Form");
        form.IsEnabled = false;
        try {
            if (!Disable) {
                Save(source,config,user,pass);
                source = config;
                savedAccount = user;
                hasPassword = true;
                plain.Clear();
                password.Clear();
                reveal.IsChecked = false;
                plain.Visibility = Visibility.Collapsed;
                password.Visibility = Visibility.Visible;
                Get<TextBlock>("PassHint").Text = "已保存，留空沿用原密码";
                Get<TextBlock>("PassHint").Visibility = Visibility.Visible;
            }
            bool enable = Automatic;
            if (Disable || (enable && !installed)) {
                connect.Content = "正在更新设置…";
                Message("正在更新自动联网任务", "#58667C");
                if (await Task.Run(() => ChangeTasks(enable)) != 0) {
                    Message("任务更新失败，请检查任务计划服务后重试",error);
                    return;
                }
                previous = false;
                installed = enable;
                if (!enable) {
                    Message("已关闭自动联网，原有配置已保留", "#007569");
                    return;
                }
            }
            connect.Content = "正在连接…";
            Message(installed ? "已启用自动联网，正在认证" : "设置已保存，正在认证", "#58667C");
            int result = await Task.Run(() => Run(exe, "", folder));
            string prefix = installed ? "自动联网已开启 · " : "设置已保存 · ";
            switch (result) {
                case 0: Message(prefix+"校园网已在线", "#007569"); break;
                case 2: Message(prefix+"请先接入校园网", error); break;
                case 3: Message(prefix+"请检查账号设置或多网卡配置", error); break;
                case 4: Message(prefix+"无法完成认证，请检查网络后重试", error); break;
                case 5: Message(prefix+"认证被拒绝，请检查账号、密码和后缀", error); break;
                default: Message(prefix+"认证异常，请查看运行日志", error); break;
            }
        } catch (Exception) {
            Message("操作未完成，请检查文件夹权限和程序文件是否完整",error);
        } finally {
            busy = false;
            form.IsEnabled = true;
            Refresh(true);
        }
    }
}
