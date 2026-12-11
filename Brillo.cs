// Brillo - control de brillo de pantalla para Windows
// Compatible con el compilador csc.exe de .NET Framework 4 (C# 5): sin $"", sin ?. , sin out var.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Brillo
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool nuevo;
            using (Mutex m = new Mutex(true, "Brillo_dmena_unica_instancia", out nuevo))
            {
                if (!nuevo)
                {
                    bool esperar = Array.IndexOf(args, "--reinicio") >= 0, conseguido = false;
                    if (esperar)
                    {
                        try { conseguido = m.WaitOne(8000); }
                        catch (AbandonedMutexException) { conseguido = true; }
                    }
                    if (!conseguido) { MessageBox.Show("Brillo ya está abierto (mira en la bandeja del sistema).", "Brillo"); return; }
                }
                try { Native.SetProcessDPIAware(); } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm(Array.IndexOf(args, "--bandeja") >= 0));
            }
        }
    }

    // ------------------------------------------------------------------ Win32
    static class Native
    {
        public const uint WM_SYSCOMMAND = 0x0112;
        public const int SC_MONITORPOWER = 0xF170;
        public static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);

        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int left, top, right, bottom; }
        public delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref RECT rc, IntPtr data);
        [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct PHYSICAL_MONITOR
        {
            public IntPtr hPhysicalMonitor;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szPhysicalMonitorDescription;
        }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct MONITORINFOEX
        {
            public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFOEX info);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct DISPLAY_DEVICE
        {
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
            public int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool EnumDisplayDevices(string device, uint index, ref DISPLAY_DEVICE dd, uint flags);

        [DllImport("dxva2.dll")] public static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint count);
        [DllImport("dxva2.dll")] public static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint size, [Out] PHYSICAL_MONITOR[] arr);
        [DllImport("dxva2.dll")] public static extern bool GetMonitorBrightness(IntPtr h, out uint min, out uint cur, out uint max);
        [DllImport("dxva2.dll")] public static extern bool SetMonitorBrightness(IntPtr h, uint value);
        [DllImport("dxva2.dll")] public static extern bool DestroyPhysicalMonitor(IntPtr h);

        [StructLayout(LayoutKind.Sequential)]
        public struct RAMP
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public ushort[] Red;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public ushort[] Green;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public ushort[] Blue;
        }
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr CreateDC(string driver, string device, string output, IntPtr init);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern bool SetDeviceGammaRamp(IntPtr hdc, ref RAMP ramp);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);

        // Magnification API: filtros de color a pantalla completa (requiere proceso de 64 bits)
        [StructLayout(LayoutKind.Sequential)]
        public struct MAGCOLOREFFECT { [MarshalAs(UnmanagedType.ByValArray, SizeConst = 25)] public float[] m; }
        [DllImport("Magnification.dll")] public static extern bool MagInitialize();
        [DllImport("Magnification.dll")] public static extern bool MagUninitialize();
        [DllImport("Magnification.dll")] public static extern bool MagSetFullscreenColorEffect(ref MAGCOLOREFFECT e);

        // Hook de ratón de bajo nivel (rueda sobre el icono de la bandeja)
        public delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc fn, IntPtr hMod, uint threadId);
        [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int n, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int x, y; }
        [StructLayout(LayoutKind.Sequential)] public struct MSLLHOOKSTRUCT { public POINT pt; public uint mouseData, flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] public struct NOTIFYICONIDENTIFIER { public uint cbSize; public IntPtr hWnd; public uint uID; public Guid guidItem; }
        [DllImport("shell32.dll")] public static extern int Shell_NotifyIconGetRect(ref NOTIFYICONIDENTIFIER id, out RECT rc);

        // Inactividad y teclado
        [StructLayout(LayoutKind.Sequential)] public struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }
        [DllImport("user32.dll")] public static extern bool GetLastInputInfo(ref LASTINPUTINFO lii);
        [DllImport("kernel32.dll")] public static extern uint GetTickCount();
        [DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);

        [DllImport("powrprof.dll")] public static extern uint CallNtPowerInformation(int level, IntPtr inBuf, uint inLen, out uint outBuf, uint outLen);
        [DllImport("shell32.dll")] public static extern int SHQueryUserNotificationState(out int state);
        [DllImport("user32.dll")] public static extern IntPtr RegisterPowerSettingNotification(IntPtr hRecipient, ref Guid powerSetting, int flags);
        public static Guid GUID_CONSOLE_DISPLAY_STATE = new Guid("6FE69556-704A-47A0-8F24-C28D936FDA47");

        // ¿Hay un vídeo reproduciéndose o una app a pantalla completa?
        public static bool PantallaOcupada()
        {
            try
            {
                uint estado;
                // SystemExecutionState (16): ES_DISPLAY_REQUIRED (0x2) = alguna app pide mantener la pantalla encendida (vídeo, llamada...)
                if (CallNtPowerInformation(16, IntPtr.Zero, 0, out estado, 4) == 0 && (estado & 0x2) != 0) return true;
            }
            catch { }
            try
            {
                int q;
                // 2 = app a pantalla completa, 3 = juego D3D a pantalla completa, 4 = modo presentación
                if (SHQueryUserNotificationState(out q) == 0 && (q == 2 || q == 3 || q == 4)) return true;
            }
            catch { }
            return false;
        }

        public static uint MsInactivo()
        {
            var lii = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO)) };
            if (!GetLastInputInfo(ref lii)) return 0;
            return unchecked(GetTickCount() - lii.dwTime);
        }
    }

    // ------------------------------------------------------------------ Controladores de brillo
    interface IControl
    {
        string Nombre { get; }
        string Dispositivo { get; }   // \\.\DISPLAYn de la pantalla a la que pertenece
        int Leer();            // -1 si no se puede leer
        bool Poner(int pct);   // 0..100
    }

    // Pantalla interna de portátil (WMI)
    class ControlWmi : IControl
    {
        public string Nombre { get { return "Pantalla integrada (WMI)"; } }
        public string Dispositivo { get; set; }

        public ControlWmi() { Dispositivo = BuscarPantalla(); }

        // Empareja el id de hardware del panel (p. ej. BOE0812) con el monitor de cada pantalla de Windows
        static string BuscarPantalla()
        {
            try
            {
                string hwid = null;
                using (var s = new ManagementObjectSearcher("root\\WMI", "SELECT InstanceName FROM WmiMonitorBrightness"))
                    foreach (ManagementObject o in s.Get())
                    {
                        var partes = Convert.ToString(o["InstanceName"]).Split('\\');
                        if (partes.Length > 1) { hwid = partes[1]; break; }
                    }
                if (string.IsNullOrEmpty(hwid)) return "";
                foreach (var sc in Screen.AllScreens)
                    for (uint i = 0; i < 4; i++)
                    {
                        var dd = new Native.DISPLAY_DEVICE { cb = Marshal.SizeOf(typeof(Native.DISPLAY_DEVICE)) };
                        if (!Native.EnumDisplayDevices(sc.DeviceName, i, ref dd, 0)) break;
                        if (dd.DeviceID != null && dd.DeviceID.IndexOf("\\" + hwid + "\\", StringComparison.OrdinalIgnoreCase) >= 0) return sc.DeviceName;
                    }
            }
            catch { }
            return "";
        }

        public static bool Disponible()
        {
            try
            {
                using (var s = new ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods"))
                using (var r = s.Get()) return r.Count > 0;
            }
            catch { return false; }
        }

        public int Leer()
        {
            try
            {
                using (var s = new ManagementObjectSearcher("root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                    foreach (ManagementObject o in s.Get()) return Convert.ToInt32(o["CurrentBrightness"]);
            }
            catch { }
            return -1;
        }

        public bool Poner(int pct)
        {
            bool ok = false;
            try
            {
                using (var s = new ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods"))
                    foreach (ManagementObject o in s.Get())
                    {
                        o.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)pct });
                        ok = true;
                    }
            }
            catch { }
            return ok;
        }
    }

    // Monitor externo con DDC/CI
    class ControlDdc : IControl
    {
        IntPtr h; uint min, max; string nombre, dispositivo;
        public string Dispositivo { get { return dispositivo; } }
        ControlDdc(IntPtr h, uint min, uint max, string desc, string dispositivo)
        {
            this.h = h; this.min = min; this.max = max; this.dispositivo = dispositivo;
            nombre = string.IsNullOrEmpty(desc) ? "Monitor externo (DDC/CI)" : desc + " (DDC/CI)";
        }
        public string Nombre { get { return nombre; } }

        public int Leer()
        {
            uint mn, cur, mx;
            if (!Native.GetMonitorBrightness(h, out mn, out cur, out mx) || mx <= mn) return -1;
            return (int)Math.Round((cur - mn) * 100.0 / (mx - mn));
        }

        public bool Poner(int pct)
        {
            uint v = (uint)Math.Round(min + (max - min) * pct / 100.0);
            return Native.SetMonitorBrightness(h, v);
        }

        public void Liberar() { try { Native.DestroyPhysicalMonitor(h); } catch { } }

        public static List<ControlDdc> Detectar()
        {
            var lista = new List<ControlDdc>();
            var handles = new List<IntPtr>();
            Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, delegate (IntPtr hm, IntPtr dc, ref Native.RECT rc, IntPtr d) { handles.Add(hm); return true; }, IntPtr.Zero);
            foreach (IntPtr hm in handles)
            {
                var mi = new Native.MONITORINFOEX { cbSize = Marshal.SizeOf(typeof(Native.MONITORINFOEX)) };
                string disp = Native.GetMonitorInfo(hm, ref mi) ? mi.szDevice : "";
                uint n;
                if (!Native.GetNumberOfPhysicalMonitorsFromHMONITOR(hm, out n) || n == 0) continue;
                var arr = new Native.PHYSICAL_MONITOR[n];
                if (!Native.GetPhysicalMonitorsFromHMONITOR(hm, n, arr)) continue;
                foreach (var pm in arr)
                {
                    uint mn, cur, mx;
                    if (Native.GetMonitorBrightness(pm.hPhysicalMonitor, out mn, out cur, out mx) && mx > mn)
                        lista.Add(new ControlDdc(pm.hPhysicalMonitor, mn, mx, pm.szPhysicalMonitorDescription, disp));
                    else
                        Native.DestroyPhysicalMonitor(pm.hPhysicalMonitor);
                }
            }
            return lista;
        }
    }

    // Atenuación por software (rampa gamma) para cualquier pantalla
    class ControlGamma : IControl
    {
        string dispositivo;
        int brillo = 100;
        float fr = 1, fg = 1, fb = 1; bool finv;      // filtro de color de esta pantalla
        public int LimiteAplicado = 100;              // brillo que Windows dejó aplicar realmente
        public bool FiltroRecortado;                  // Windows no dejó aplicar el filtro completo
        public ControlGamma(string dispositivo) { this.dispositivo = dispositivo; }
        public string Dispositivo { get { return dispositivo; } }
        public string Nombre { get { return dispositivo.Replace("\\\\.\\", "") + " (software)"; } }
        public int Leer() { return brillo; }

        public bool Poner(int pct) { brillo = pct; return Refrescar(); }

        public void PonerFiltro(float r, float g, float b, bool invertir)
        {
            if (r == fr && g == fg && b == fb && invertir == finv) return;
            fr = r; fg = g; fb = b; finv = invertir;
            Refrescar();
        }

        // Quita el brillo por software (deja el filtro)
        public void Restaurar() { brillo = 100; Refrescar(); }

        // Todo a la normalidad (al salir de la app)
        public void Identidad() { brillo = 100; fr = fg = fb = 1; finv = false; Aplicar(1.0, 1, 1, 1, false); }

        // Windows rechaza rampas muy extremas si no se desbloquea en el registro: si falla,
        // primero subimos el brillo y después rebajamos la fuerza del filtro hasta que lo acepte.
        public bool Refrescar()
        {
            for (int t = 100; t >= 0; t -= 20)
            {
                float r = 1 + (fr - 1) * t / 100f, g = 1 + (fg - 1) * t / 100f, b = 1 + (fb - 1) * t / 100f;
                bool inv = finv && t == 100;
                for (int p = Math.Max(brillo, 5); p <= 100; p += 5)
                {
                    if (Aplicar(p / 100.0, r, g, b, inv))
                    {
                        LimiteAplicado = p;
                        FiltroRecortado = t < 100 && (fr != 1 || fg != 1 || fb != 1 || finv);
                        return true;
                    }
                }
            }
            return false;
        }

        bool Aplicar(double f, float r, float g, float b, bool invertir)
        {
            IntPtr dc = Native.CreateDC(null, dispositivo, null, IntPtr.Zero);
            if (dc == IntPtr.Zero) return false;
            try
            {
                var rampa = new Native.RAMP { Red = new ushort[256], Green = new ushort[256], Blue = new ushort[256] };
                for (int i = 0; i < 256; i++)
                {
                    double v = (invertir ? 255 - i : i) * 256.0 * f;
                    rampa.Red[i] = Recortar(v * r);
                    rampa.Green[i] = Recortar(v * g);
                    rampa.Blue[i] = Recortar(v * b);
                }
                return Native.SetDeviceGammaRamp(dc, ref rampa);
            }
            finally { Native.DeleteDC(dc); }
        }

        static ushort Recortar(double v) { return (ushort)Math.Max(0, Math.Min(65535, v)); }
    }

    // Filtro elegido para una pantalla
    class EstadoFiltro
    {
        public int Tipo, Intensidad = 60, R = 100, G = 80, B = 60;
        public EstadoFiltro Copia() { return (EstadoFiltro)MemberwiseClone(); }
        public bool Igual(EstadoFiltro o)
        {
            if (o == null || o.Tipo != Tipo) return false;
            if (Tipo == 0 || Tipo == Filtros.INVERTIDO) return true;
            if (Tipo == Filtros.PERSONALIZADO) return R == o.R && G == o.G && B == o.B;
            return Intensidad == o.Intensidad;
        }
        public override string ToString() { return string.Format("{0},{1},{2},{3},{4}", Tipo, Intensidad, R, G, B); }
        public static EstadoFiltro Leer(string txt)
        {
            var e = new EstadoFiltro();
            try
            {
                var p = txt.Split(',');
                e.Tipo = Math.Max(0, Math.Min(Filtros.Nombres.Length - 1, int.Parse(p[0])));
                e.Intensidad = int.Parse(p[1]); e.R = int.Parse(p[2]); e.G = int.Parse(p[3]); e.B = int.Parse(p[4]);
            }
            catch { }
            return e;
        }
    }

    // ------------------------------------------------------------------ Filtros de color
    static class Filtros
    {
        public static readonly string[] Nombres = { "Ninguno", "Cálido", "Grises", "Sepia", "Invertido", "Personalizado" };
        public const int INVERTIDO = 4, PERSONALIZADO = 5;

        // Grises y sepia mezclan canales: solo se pueden hacer a pantalla completa (todas las pantallas)
        public static bool SoloTodas(int tipo) { return tipo == 2 || tipo == 3; }

        // Multiplicadores por canal para hacer el filtro con la rampa gamma de una sola pantalla
        public static void Multiplicadores(EstadoFiltro e, out float r, out float g, out float b, out bool invertir)
        {
            r = g = b = 1; invertir = false;
            if (e.Tipo == 1) Kelvin(6500 - 4600 * Math.Max(0, Math.Min(100, e.Intensidad)) / 100f, out r, out g, out b);
            else if (e.Tipo == PERSONALIZADO) { r = e.R / 100f; g = e.G / 100f; b = e.B / 100f; }
            else if (e.Tipo == INVERTIDO) invertir = true;
        }
        static bool activo;

        public static bool Aplicar(EstadoFiltro est)
        {
            int tipo = est.Tipo;
            if (!activo)
            {
                if (tipo == 0) return true;
                try { if (!Native.MagInitialize()) return false; } catch { return false; }
                activo = true;
            }
            var e = new Native.MAGCOLOREFFECT { m = Matriz(est) };
            try { return Native.MagSetFullscreenColorEffect(ref e); } catch { return false; }
        }

        public static void Quitar()
        {
            if (!activo) return;
            try
            {
                var e = new Native.MAGCOLOREFFECT { m = Identidad() };
                Native.MagSetFullscreenColorEffect(ref e);
                Native.MagUninitialize();
            }
            catch { }
            activo = false;
        }

        static float[] Identidad() { var m = new float[25]; for (int i = 0; i < 5; i++) m[i * 5 + i] = 1; return m; }

        // Matriz 5x5 por filas: fila = canal de entrada (R,G,B,A,1), columna = canal de salida
        static float[] Matriz(EstadoFiltro est)
        {
            int tipo = est.Tipo, intensidad = est.Intensidad;
            float f = Math.Max(0, Math.Min(100, intensidad)) / 100f;
            var I = Identidad();
            if (tipo == 0) return I;
            if (tipo == 1)
            {
                float r, g, b;
                Kelvin(6500 - 4600 * f, out r, out g, out b);   // de 6500 K (neutro) a 1900 K (vela)
                I[0] = r; I[6] = g; I[12] = b;
                return I;
            }
            if (tipo == PERSONALIZADO)
            {
                I[0] = est.R / 100f; I[6] = est.G / 100f; I[12] = est.B / 100f;
                return I;
            }
            float[] F;
            switch (tipo)
            {
                case 2: F = new float[] { .299f, .299f, .299f, 0, 0, .587f, .587f, .587f, 0, 0, .114f, .114f, .114f, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1 }; break;
                case 3: F = new float[] { .393f, .349f, .272f, 0, 0, .769f, .686f, .534f, 0, 0, .189f, .168f, .131f, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1 }; break;
                default: F = new float[] { -1, 0, 0, 0, 0, 0, -1, 0, 0, 0, 0, 0, -1, 0, 0, 0, 0, 0, 1, 0, 1, 1, 1, 0, 1 }; f = 1; break; // invertido siempre al 100 %
            }
            var m = new float[25];
            for (int i = 0; i < 25; i++) m[i] = I[i] + (F[i] - I[i]) * f;
            return m;
        }

        // Aproximación de Tanner Helland: temperatura de color -> multiplicadores RGB (0..1)
        static void Kelvin(double k, out float r, out float g, out float b)
        {
            double t = k / 100.0, R, Gr, B;
            if (t <= 66) R = 255; else R = 329.698727446 * Math.Pow(t - 60, -0.1332047592);
            if (t <= 66) Gr = 99.4708025861 * Math.Log(t) - 161.1195681661; else Gr = 288.1221695283 * Math.Pow(t - 60, -0.0755148492);
            if (t >= 66) B = 255; else if (t <= 19) B = 0; else B = 138.5177312231 * Math.Log(t - 10) - 305.0447927307;
            r = (float)Math.Max(0, Math.Min(1, R / 255)); g = (float)Math.Max(0, Math.Min(1, Gr / 255)); b = (float)Math.Max(0, Math.Min(1, B / 255));
        }
    }

    // ------------------------------------------------------------------ Cortina negra
    // Mientras la pantalla está "apagada" cubrimos cada monitor de negro: si Windows la enciende
    // un instante por mover el ratón, solo se ve negro hasta que la volvemos a apagar.
    class Cortina : Form
    {
        public Cortina(Rectangle zona)
        {
            FormBorderStyle = FormBorderStyle.None;
            BackColor = Color.Black;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            Bounds = zona;
            TopMost = true;
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 /* NOACTIVATE */ | 0x80 /* TOOLWINDOW */ | 0x8 /* TOPMOST */;
                return cp;
            }
        }
    }

    // ------------------------------------------------------------------ Estilo
    static class G
    {
        public static readonly Color Oro = Color.Gold;                       // #FFD700
        public static readonly Color OroOscuro = Color.FromArgb(184, 134, 11);
        public static readonly Color Fondo = Color.FromArgb(22, 23, 28);
        public static readonly Color Panel = Color.FromArgb(36, 38, 46);
        public static readonly Color PanelHover = Color.FromArgb(48, 51, 62);
        public static readonly Color Borde = Color.FromArgb(58, 61, 74);
        public static readonly Color Texto = Color.FromArgb(236, 237, 242);
        public static readonly Color Tenue = Color.FromArgb(138, 143, 160);
        public static readonly Color Rojo = Color.FromArgb(235, 87, 100);

        public static float Escala = 1f;
        public static int S(float v) { return (int)Math.Round(v * Escala); }

        public static GraphicsPath Redondo(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = rad * 2;
            if (d > r.Height) d = r.Height;
            if (d > r.Width) d = r.Width;
            if (d < 1) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Sol(Graphics g, float cx, float cy, float radio, int pct, Color c)
        {
            int alfa = 90 + (int)(165 * pct / 100f);
            Color col = Color.FromArgb(alfa, c);
            float largo = radio * (0.35f + 0.65f * pct / 100f);
            using (var p = new Pen(col, Math.Max(2f, radio * 0.28f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                for (int i = 0; i < 8; i++)
                {
                    double a = i * Math.PI / 4;
                    float r1 = radio * 1.35f;
                    g.DrawLine(p, (float)(cx + Math.Cos(a) * r1), (float)(cy + Math.Sin(a) * r1),
                                  (float)(cx + Math.Cos(a) * (r1 + largo)), (float)(cy + Math.Sin(a) * (r1 + largo)));
                }
            using (var b = new SolidBrush(col)) g.FillEllipse(b, cx - radio, cy - radio, radio * 2, radio * 2);
        }
    }

    abstract class Lienzo : Control
    {
        protected Lienzo()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                     ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = G.Fondo;
            ForeColor = G.Texto;
        }
    }

    // Slider dorado con bolita
    class GoldSlider : Lienzo
    {
        int valor = 100;
        bool arrastrando, hover;
        public event EventHandler ValueChanged;
        public Color C1 = G.OroOscuro, C2 = G.Oro;   // colores del relleno (inicio, fin)
        static Color Claro(Color c) { return Color.FromArgb(c.R + (255 - c.R) * 45 / 100, c.G + (255 - c.G) * 45 / 100, c.B + (255 - c.B) * 45 / 100); }

        public GoldSlider() { Cursor = Cursors.Hand; TabStop = true; }

        public int Value
        {
            get { return valor; }
            set
            {
                int v = Math.Max(0, Math.Min(100, value));
                if (v == valor) return;
                valor = v; Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        float Radio { get { return Height * 0.26f; } }
        float Margen { get { return Height * 0.5f; } }
        RectangleF Pista { get { float h = Height * 0.2f; return new RectangleF(Margen, Height / 2f - h / 2, Width - 2 * Margen, h); } }
        int ValorDe(int x) { var p = Pista; return (int)Math.Round((x - p.X) * 100f / p.Width); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            var p = Pista;
            float rp = p.Height / 2;

            using (var path = G.Redondo(p, rp)) using (var b = new SolidBrush(G.Panel)) g.FillPath(b, path);

            // marcas cada 25 %
            using (var b = new SolidBrush(G.Borde))
                for (int i = 1; i < 4; i++)
                {
                    float mx = p.X + p.Width * i / 4f;
                    g.FillEllipse(b, mx - 1.5f, p.Bottom + G.S(5), 3, 3);
                }

            float x = p.X + p.Width * valor / 100f;
            if (x - p.X > 0.5f)
            {
                var f = new RectangleF(p.X, p.Y, Math.Max(x - p.X, p.Height), p.Height);
                using (var path = G.Redondo(f, rp))
                using (var b = new LinearGradientBrush(new RectangleF(p.X - 1, p.Y, p.Width + 2, p.Height), C1, C2, LinearGradientMode.Horizontal))
                    g.FillPath(b, path);
            }

            float r = Radio * ((hover || arrastrando) ? 1.12f : 1f);
            float cy = Height / 2f;
            if (hover || arrastrando || Focused)
            {
                float h = r + Height * (arrastrando ? 0.2f : 0.14f);
                using (var b = new SolidBrush(Color.FromArgb(arrastrando ? 60 : 35, C2))) g.FillEllipse(b, x - h, cy - h, 2 * h, 2 * h);
            }
            using (var b = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) g.FillEllipse(b, x - r, cy - r + G.S(2), 2 * r, 2 * r);
            using (var b = new LinearGradientBrush(new RectangleF(x - r, cy - r, 2 * r, 2 * r), Claro(C2), C2, LinearGradientMode.Vertical))
                g.FillEllipse(b, x - r, cy - r, 2 * r, 2 * r);
            using (var b = new SolidBrush(Color.FromArgb(255, 252, 235))) g.FillEllipse(b, x - r * 0.34f, cy - r * 0.34f, r * 0.68f, r * 0.68f);
        }

        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button != MouseButtons.Left) return; Focus(); arrastrando = true; Value = ValorDe(e.X); Invalidate(); }
        protected override void OnMouseMove(MouseEventArgs e) { if (arrastrando) Value = ValorDe(e.X); }
        protected override void OnMouseUp(MouseEventArgs e) { arrastrando = false; Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnMouseWheel(MouseEventArgs e) { Value += e.Delta > 0 ? 5 : -5; }
        protected override bool IsInputKey(Keys k)
        {
            Keys b = k & Keys.KeyCode;
            return b == Keys.Left || b == Keys.Right || b == Keys.Up || b == Keys.Down || base.IsInputKey(k);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            int paso = e.Shift ? 10 : 1;
            switch (e.KeyCode)
            {
                case Keys.Right: case Keys.Up: Value += paso; break;
                case Keys.Left: case Keys.Down: Value -= paso; break;
                case Keys.PageUp: Value += 10; break;
                case Keys.PageDown: Value -= 10; break;
                case Keys.Home: Value = 0; break;
                case Keys.End: Value = 100; break;
            }
        }
    }

    // Botón tipo píldora
    class Pildora : Lienzo
    {
        bool hover, pulsado, seleccionado;
        public bool Peligro, IconoPower;

        public Pildora(string texto)
        {
            Text = texto;
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI Semibold", 9.5f);
        }

        public bool Seleccionado { get { return seleccionado; } set { if (seleccionado != value) { seleccionado = value; Invalidate(); } } }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color fondo, borde, texto;
            if (!Enabled) { fondo = G.Fondo; borde = seleccionado ? Color.FromArgb(140, G.Oro) : G.Panel; texto = Color.FromArgb(78, 82, 96); }
            else if (seleccionado) { fondo = G.Oro; borde = G.Oro; texto = Color.FromArgb(28, 24, 6); }
            else if (Peligro)
            {
                fondo = pulsado ? Color.FromArgb(110, 40, 50) : hover ? Color.FromArgb(84, 34, 42) : Color.FromArgb(52, 28, 34);
                borde = hover ? G.Rojo : Color.FromArgb(120, 52, 62);
                texto = Color.FromArgb(255, 168, 176);
            }
            else
            {
                fondo = pulsado ? G.Borde : hover ? G.PanelHover : G.Panel;
                borde = hover ? Color.FromArgb(150, G.Oro) : G.Borde;
                texto = hover ? G.Oro : G.Texto;
            }
            float rad = Math.Min(Height / 2f, G.S(14));
            using (var path = G.Redondo(r, rad))
            {
                using (var b = new SolidBrush(fondo)) g.FillPath(b, path);
                using (var pen = new Pen(borde, 1f)) g.DrawPath(pen, path);
            }

            // Medimos sin el relleno que añade TextRenderer por defecto, para centrar de verdad
            const TextFormatFlags fmt = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            Size ts = TextRenderer.MeasureText(g, Text, Font, new Size(int.MaxValue, int.MaxValue), fmt);
            int icono = IconoPower ? G.S(16) + G.S(8) : 0;
            int x0 = (Width - ts.Width - icono) / 2;
            if (IconoPower)
            {
                float s = G.S(16), cx = x0 + s / 2, cy = Height / 2f;
                using (var pen = new Pen(texto, Math.Max(1.8f, G.Escala * 2f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                {
                    g.DrawArc(pen, cx - s * 0.42f, cy - s * 0.38f, s * 0.84f, s * 0.84f, -55, 290);
                    g.DrawLine(pen, cx, cy - s * 0.5f, cx, cy - s * 0.05f);
                }
            }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(x0 + icono, 0, ts.Width + 2, Height), texto,
                fmt | TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; pulsado = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnEnabledChanged(EventArgs e) { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pulsado = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pulsado = false; Invalidate(); base.OnMouseUp(e); }
    }

    // Interruptor on/off con texto
    class Interruptor : Lienzo
    {
        bool activo, hover;
        public event EventHandler CheckedChanged;
        public Interruptor(string texto) { Text = texto; Cursor = Cursors.Hand; Font = new Font("Segoe UI", 9.5f); }

        public bool Checked
        {
            get { return activo; }
            set { if (activo == value) return; activo = value; Invalidate(); if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty); }
        }

        protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            float h = G.S(22), w = G.S(40);
            var pista = new RectangleF(1, (Height - h) / 2f, w, h);
            using (var path = G.Redondo(pista, h / 2))
            {
                using (var b = new SolidBrush(activo ? G.Oro : G.Panel)) g.FillPath(b, path);
                using (var pen = new Pen(activo ? G.Oro : (hover ? G.Tenue : G.Borde))) g.DrawPath(pen, path);
            }
            float d = h - G.S(6);
            float bx = activo ? pista.Right - d - G.S(3) : pista.X + G.S(3);
            using (var b = new SolidBrush(activo ? Color.FromArgb(28, 24, 6) : G.Tenue)) g.FillEllipse(b, bx, pista.Y + G.S(3), d, d);
            TextRenderer.DrawText(g, Text, Font, new Rectangle((int)w + G.S(12), 0, Width - (int)w - G.S(12), Height),
                hover ? G.Texto : G.Tenue, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }
    }

    // Cabecera: sol que crece con el brillo + porcentaje grande
    class Cabecera : Lienzo
    {
        int valor = 100;
        public string Subtitulo = "";
        Font fGrande = new Font("Segoe UI Semibold", 34f);
        Font fPeque = new Font("Segoe UI", 9f);
        public int Value { get { return valor; } set { valor = value; Invalidate(); } }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.Clear(BackColor);

            float cy = Height / 2f;
            float cx = Height / 2f;
            // halo suave detrás del sol
            using (var path = new GraphicsPath())
            {
                float hr = Height * 0.48f;
                path.AddEllipse(cx - hr, cy - hr, hr * 2, hr * 2);
                using (var pb = new PathGradientBrush(path) { CenterColor = Color.FromArgb((int)(20 + 50 * valor / 100f), G.Oro), SurroundColors = new[] { Color.FromArgb(0, G.Oro) } })
                    g.FillPath(pb, path);
            }
            G.Sol(g, cx, cy, Height * 0.15f, valor, G.Oro);

            float tx = Height + G.S(8);
            TextRenderer.DrawText(g, "BRILLO", fPeque, new Point((int)tx + G.S(3), G.S(6)), G.Tenue);
            TextRenderer.DrawText(g, valor + "%", fGrande, new Point((int)tx, G.S(18)), G.Oro);
            if (Subtitulo.Length > 0)
                TextRenderer.DrawText(g, Subtitulo, fPeque, new Rectangle(0, 0, Width - G.S(4), G.S(26)), G.Tenue,
                    TextFormatFlags.Right | TextFormatFlags.Top | TextFormatFlags.EndEllipsis);
        }
    }

    // Colores oscuros para el menú de la bandeja
    class ColoresMenu : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return G.Panel; } }
        public override Color ImageMarginGradientBegin { get { return G.Panel; } }
        public override Color ImageMarginGradientMiddle { get { return G.Panel; } }
        public override Color ImageMarginGradientEnd { get { return G.Panel; } }
        public override Color MenuBorder { get { return G.Borde; } }
        public override Color MenuItemBorder { get { return Color.FromArgb(120, G.Oro); } }
        public override Color MenuItemSelected { get { return G.PanelHover; } }
        public override Color MenuItemSelectedGradientBegin { get { return G.PanelHover; } }
        public override Color MenuItemSelectedGradientEnd { get { return G.PanelHover; } }
        public override Color SeparatorDark { get { return G.Borde; } }
        public override Color SeparatorLight { get { return G.Panel; } }
    }

    // ------------------------------------------------------------------ Ventana
    class MainForm : Form
    {
        GoldSlider slider;
        Cabecera cabecera;
        Label lblInfo, lblAviso;
        Interruptor chkSoftware, chkInicio, chkSoloClic, chkInactividad;
        NumericUpDown numInactividad;
        Pildora pMin, pHoras;
        bool unidadHoras;
        System.Windows.Forms.Timer timerInactividad;
        volatile bool apagada;          // pantalla apagada por la app: el ratón no la enciende
        bool yaApagadaPorInactividad;
        Interruptor chkRespetar;
        Pildora btnReiniciar;
        string seleccion;                                  // null = todas las pantallas
        Dictionary<string, int> valores = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        List<Pildora> pPantallas = new List<Pildora>();
        ToolTip tips = new ToolTip();
        string clavePantallas = "";
        bool sinAplicar;
        int margen, anchoUtil;
        uint ultimaOcupacion;                 // GetTickCount de la última vez que había vídeo / pantalla completa
        List<Cortina> cortinas = new List<Cortina>();
        int soltarPendiente;            // mensaje "botón soltado" que hay que tragarse tras el clic que despierta
        Native.LowLevelMouseProc hookTecladoProc;
        IntPtr hookTeclado;
        List<KeyValuePair<Control, int>> abajo = new List<KeyValuePair<Control, int>>(); // controles que se desplazan con los sliders RGB
        bool ocultoAlInicio;
        Native.LowLevelMouseProc hookProc;
        IntPtr hook, trayHwnd;
        uint trayId;
        const string RUN = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";
        List<Pildora> pildoras = new List<Pildora>();
        List<Pildora> pFiltros = new List<Pildora>();
        GoldSlider sliderFiltro;
        GoldSlider[] slidersRgb = new GoldSlider[3];
        Panel sep2;
        Label lblFiltro;
        Dictionary<string, EstadoFiltro> filtros = new Dictionary<string, EstadoFiltro>(StringComparer.OrdinalIgnoreCase);
        EstadoFiltro filtroBase = new EstadoFiltro();     // para pantallas sin ajuste guardado
        bool cargandoUI;
        System.Windows.Forms.Timer debounceFiltro;
        int[] presets = { 0, 25, 50, 75, 100 };
        NotifyIcon tray;
        System.Windows.Forms.Timer debounce;
        List<IControl> hardware = new List<IControl>();
        List<ControlGamma> gamma = new List<ControlGamma>();
        bool saliendo, iniciado;
        const string REG = "Software\\BrilloApp";

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);

        public MainForm(bool enBandeja)
        {
            ocultoAlInicio = enBandeja;
            using (var gr = CreateGraphics()) G.Escala = gr.DpiX / 96f;
            Func<float, int> S = G.S;

            Text = "Brillo";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = G.Fondo;
            ForeColor = G.Texto;
            Font = new Font("Segoe UI", 9.5f);
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(S(440), S(688));
            Icon = CrearIcono();

            int m = S(24), ancho = S(440) - 2 * m;
            margen = m; anchoUtil = ancho;

            cabecera = new Cabecera { Bounds = new Rectangle(m - S(6), S(16), ancho + S(6), S(86)) };
            Controls.Add(cabecera);

            slider = new GoldSlider { Bounds = new Rectangle(m - S(10), S(112), ancho + S(20), S(44)) };
            slider.ValueChanged += delegate { cabecera.Value = slider.Value; MarcarPreset(); if (!sinAplicar) { debounce.Stop(); debounce.Start(); } };
            Controls.Add(slider);

            int gap = S(8), pw = (ancho - gap * (presets.Length - 1)) / presets.Length;
            for (int i = 0; i < presets.Length; i++)
            {
                int val = presets[i];
                var b = new Pildora(val + "%") { Bounds = new Rectangle(m + i * (pw + gap), S(166), pw, S(32)) };
                b.Click += delegate { slider.Value = val; slider.Focus(); };
                pildoras.Add(b);
                Controls.Add(b);
            }

            var btnApagar = new Pildora("Apagar pantalla") { Peligro = true, IconoPower = true, Bounds = new Rectangle(m, S(212), ancho, S(48)) };
            btnApagar.Font = new Font("Segoe UI Semibold", 11f);
            btnApagar.Click += delegate { ApagarPantalla(); };
            Controls.Add(btnApagar);

            Controls.Add(new Panel { BackColor = G.Borde, Bounds = new Rectangle(m, S(278), ancho, 1) });

            // ---- Filtros de color
            lblFiltro = new Label { Text = "FILTRO", ForeColor = G.Tenue, BackColor = G.Fondo, Font = new Font("Segoe UI", 9f), Bounds = new Rectangle(m, S(290), ancho, S(20)) };
            Controls.Add(lblFiltro);
            int fw3 = (ancho - 2 * gap) / 3;
            for (int i = 0; i < Filtros.Nombres.Length; i++)
            {
                int tipo = i;
                var b = new Pildora(Filtros.Nombres[i]) { Bounds = new Rectangle(m + (i % 3) * (fw3 + gap), S(314) + (i / 3) * S(40), fw3, S(32)) };
                b.Click += delegate { PonerFiltro(tipo); };
                pFiltros.Add(b);
                Controls.Add(b);
            }
            sliderFiltro = new GoldSlider { Bounds = new Rectangle(m - S(10), S(394), ancho + S(20), S(36)) };
            sliderFiltro.Value = 60;
            sliderFiltro.ValueChanged += delegate { CambioSlidersFiltro(); };
            Controls.Add(sliderFiltro);
            debounceFiltro = new System.Windows.Forms.Timer { Interval = 40 };
            debounceFiltro.Tick += delegate { debounceFiltro.Stop(); AplicarFiltros(); };

            Color[,] cols = { { Color.FromArgb(110, 20, 30), Color.FromArgb(255, 72, 84) },
                              { Color.FromArgb(18, 90, 40), Color.FromArgb(70, 215, 110) },
                              { Color.FromArgb(20, 45, 120), Color.FromArgb(80, 145, 255) } };
            for (int i = 0; i < 3; i++)
            {
                int canal = i;
                var sl = new GoldSlider { Bounds = new Rectangle(m - S(10), S(394) + i * S(34), ancho + S(20), S(34)), Visible = false };
                sl.C1 = cols[i, 0]; sl.C2 = cols[i, 1];
                sl.Value = i == 0 ? 100 : i == 1 ? 80 : 60;
                sl.ValueChanged += delegate { CambioSlidersFiltro(); };
                slidersRgb[i] = sl;
                Controls.Add(sl);
            }

            sep2 = new Panel { BackColor = G.Borde, Bounds = new Rectangle(m, S(442), ancho, 1) };
            Controls.Add(sep2);

            chkSoftware = new Interruptor("Atenuación por software (monitores sin DDC/CI)") { Bounds = new Rectangle(m, S(454), ancho, S(30)) };
            chkSoftware.CheckedChanged += delegate { CambiarModo(); };
            Controls.Add(chkSoftware);

            chkInicio = new Interruptor("Iniciar con Windows (en la bandeja)") { Bounds = new Rectangle(m, S(486), ancho, S(30)) };
            Controls.Add(chkInicio);

            chkSoloClic = new Interruptor("Encender solo con clic o tecla (no al mover el ratón)") { Bounds = new Rectangle(m, S(518), ancho, S(30)) };
            Controls.Add(chkSoloClic);

            // Fila: [x] Apagar pantalla tras [ 15 ] (min) (horas)
            chkInactividad = new Interruptor("Apagar pantalla tras") { Bounds = new Rectangle(m, S(550), S(196), S(30)) };
            Controls.Add(chkInactividad);
            numInactividad = new NumericUpDown
            {
                Minimum = 1, Maximum = 999, Value = 15,
                BackColor = G.Panel, ForeColor = G.Texto, BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10f), TextAlign = HorizontalAlignment.Center,
                Bounds = new Rectangle(m + S(198), S(551), S(62), S(28))
            };
            Controls.Add(numInactividad);
            pMin = new Pildora("min") { Bounds = new Rectangle(m + S(268), S(551), S(56), S(28)) };
            pHoras = new Pildora("horas") { Bounds = new Rectangle(m + S(330), S(551), ancho - S(330), S(28)) };
            pMin.Click += delegate { PonerUnidad(false); };
            pHoras.Click += delegate { PonerUnidad(true); };
            Controls.Add(pMin); Controls.Add(pHoras);

            chkRespetar = new Interruptor("No apagar con vídeo o pantalla completa") { Bounds = new Rectangle(m, S(584), ancho, S(30)) };
            Controls.Add(chkRespetar);

            lblInfo = new Label { ForeColor = G.Tenue, BackColor = G.Fondo, Font = new Font("Segoe UI", 8.5f), Bounds = new Rectangle(m, S(622), ancho, S(32)) };
            Controls.Add(lblInfo);
            lblAviso = new Label { ForeColor = Color.FromArgb(255, 160, 120), BackColor = G.Fondo, Font = new Font("Segoe UI", 8.5f), Bounds = new Rectangle(m, S(654), ancho - S(112), S(32)) };
            Controls.Add(lblAviso);
            btnReiniciar = new Pildora("Reiniciar app") { Bounds = new Rectangle(m + ancho - S(104), S(656), S(104), S(28)), Visible = false };
            btnReiniciar.Font = new Font("Segoe UI Semibold", 9f);
            btnReiniciar.Click += delegate { Reiniciar(); };
            Controls.Add(btnReiniciar);

            foreach (Control c in new Control[] { sep2, chkSoftware, chkInicio, chkSoloClic, chkInactividad, numInactividad, pMin, pHoras, chkRespetar, lblInfo, lblAviso, btnReiniciar })
                abajo.Add(new KeyValuePair<Control, int>(c, c.Top));

            timerInactividad = new System.Windows.Forms.Timer { Interval = 1000 };
            timerInactividad.Tick += delegate { ComprobarInactividad(); };

            debounce = new System.Windows.Forms.Timer { Interval = 120 };
            debounce.Tick += delegate { debounce.Stop(); if (iniciado) Aplicar(slider.Value); };

            // Bandeja del sistema
            var menu = new ContextMenuStrip { Renderer = new ToolStripProfessionalRenderer(new ColoresMenu()), ShowImageMargin = false, Font = new Font("Segoe UI", 9.5f) };
            menu.Items.Add("Mostrar", null, delegate { Mostrar(); });
            menu.Items.Add("Apagar pantalla", null, delegate { ApagarPantalla(); });
            menu.Items.Add(new ToolStripSeparator());
            foreach (int p in new[] { 100, 75, 50, 25, 0 })
            {
                int val = p;
                menu.Items.Add("Brillo " + val + "%", null, delegate { slider.Value = val; });
            }
            menu.Items.Add(new ToolStripSeparator());
            var sub = new ToolStripMenuItem("Filtro") { ForeColor = G.Texto };
            for (int i = 0; i < Filtros.Nombres.Length; i++)
            {
                int tipo = i;
                sub.DropDownItems.Add(new ToolStripMenuItem(Filtros.Nombres[i], null, delegate { PonerFiltro(tipo); }) { ForeColor = G.Texto });
            }
            sub.DropDown.Renderer = menu.Renderer;
            ((ToolStripDropDownMenu)sub.DropDown).ShowImageMargin = false;
            menu.Items.Add(sub);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Reiniciar app", null, delegate { Reiniciar(); });
            menu.Items.Add("Salir", null, delegate { saliendo = true; Close(); });
            foreach (ToolStripItem it in menu.Items) it.ForeColor = G.Texto;
            tray = new NotifyIcon { Icon = Icon, Text = "Brillo", Visible = true, ContextMenuStrip = menu };
            tray.MouseClick += delegate (object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Mostrar(); };

            Shown += delegate { slider.Focus(); };
            Resize += delegate { if (WindowState == FormWindowState.Minimized) Hide(); };
            FormClosing += delegate (object s, FormClosingEventArgs e)
            {
                if (!saliendo && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); return; }
                Guardar();
                Filtros.Quitar();
                foreach (var g in gamma) g.Identidad();
                foreach (var c in hardware) { var d = c as ControlDdc; if (d != null) d.Liberar(); }
                if (hook != IntPtr.Zero) Native.UnhookWindowsHookEx(hook);
                if (hookTeclado != IntPtr.Zero) Native.UnhookWindowsHookEx(hookTeclado);
                tray.Visible = false;
            };

            // Iniciar con Windows
            bool inicio = false;
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RUN)) inicio = k != null && k.GetValue("Brillo") != null;
                if (inicio) PonerInicio(true); // por si el .exe se ha movido de sitio
            }
            catch { }
            chkInicio.Checked = inicio;
            chkInicio.CheckedChanged += delegate { PonerInicio(chkInicio.Checked); };

            Inicializar();
            CargarInactividad();
            InstalarRueda();
            InstalarTeclado();
            timerInactividad.Start();
            if (ocultoAlInicio) tray.Text = "Brillo: " + slider.Value + "% (rueda para cambiar)";
        }

        // ---- Filtros por pantalla
        EstadoFiltro EstadoDe(string disp)
        {
            EstadoFiltro e;
            if (!filtros.TryGetValue(disp, out e)) { e = filtroBase.Copia(); filtros[disp] = e; }
            return e;
        }

        // Filtro que muestra la interfaz: el de la pantalla elegida, o el común si todas tienen el mismo
        // (null si con "Todas" cada pantalla tiene uno distinto)
        EstadoFiltro EstadoUI()
        {
            if (seleccion != null) return EstadoDe(seleccion);
            EstadoFiltro primero = null;
            foreach (var g in gamma)
            {
                var e = EstadoDe(g.Dispositivo);
                if (primero == null) primero = e;
                else if (!primero.Igual(e)) return null;
            }
            return primero ?? filtroBase;
        }

        void PonerFiltro(int tipo)
        {
            if (Filtros.SoloTodas(tipo) && seleccion != null) Seleccionar(null); // grises/sepia: siempre todas
            var e = new EstadoFiltro { Tipo = tipo, Intensidad = sliderFiltro.Value, R = slidersRgb[0].Value, G = slidersRgb[1].Value, B = slidersRgb[2].Value };
            foreach (var g in gamma)
            {
                if (EnObjetivo(g.Dispositivo)) filtros[g.Dispositivo] = e.Copia();
                else if (Filtros.SoloTodas(EstadoDe(g.Dispositivo).Tipo)) EstadoDe(g.Dispositivo).Tipo = 0; // no puede quedar a medias
            }
            filtroBase = e.Copia();
            SincronizarFiltroUI();
            AplicarFiltros();
        }

        void CambioSlidersFiltro()
        {
            if (!cargandoUI)
            {
                var ui = EstadoUI();
                if (ui != null)
                {
                    var e = ui.Copia();
                    e.Intensidad = sliderFiltro.Value; e.R = slidersRgb[0].Value; e.G = slidersRgb[1].Value; e.B = slidersRgb[2].Value;
                    foreach (var g in gamma) if (EnObjetivo(g.Dispositivo)) filtros[g.Dispositivo] = e.Copia();
                    filtroBase = e.Copia();
                }
                debounceFiltro.Stop();
                debounceFiltro.Start();
            }
            ActualizarEtiquetaFiltro();
        }

        // Pone botones y sliders según la pantalla elegida
        void SincronizarFiltroUI()
        {
            var e = EstadoUI();
            cargandoUI = true;
            if (e != null)
            {
                sliderFiltro.Value = e.Intensidad;
                slidersRgb[0].Value = e.R; slidersRgb[1].Value = e.G; slidersRgb[2].Value = e.B;
            }
            cargandoUI = false;
            for (int i = 0; i < pFiltros.Count; i++)
            {
                pFiltros[i].Seleccionado = e != null && e.Tipo == i;
                pFiltros[i].Enabled = !(Filtros.SoloTodas(i) && seleccion != null);
            }
            ActualizarEtiquetaFiltro();
        }

        void ActualizarEtiquetaFiltro()
        {
            var e = EstadoUI();
            int tipo = e == null ? -1 : e.Tipo;
            string extra;
            if (e == null) extra = "  ·  distinto en cada pantalla";
            else if (tipo == 0) extra = "  ·  desactivado";
            else if (tipo == 1) extra = string.Format("  ·  temperatura {0} K", (int)(6500 - 4600 * sliderFiltro.Value / 100f) / 100 * 100);
            else if (tipo == Filtros.INVERTIDO) extra = "";
            else if (tipo == Filtros.PERSONALIZADO) extra = string.Format("  ·  R {0}%  G {1}%  B {2}%", slidersRgb[0].Value, slidersRgb[1].Value, slidersRgb[2].Value);
            else extra = "  ·  intensidad " + sliderFiltro.Value + "%";
            if (seleccion != null && pPantallas.Count > 0) extra += "  ·  pantalla " + NumeroPantalla(seleccion);
            lblFiltro.Text = "FILTRO" + extra;
            bool rgb = tipo == Filtros.PERSONALIZADO;
            sliderFiltro.Visible = tipo > 0 && tipo != Filtros.INVERTIDO && !rgb;
            foreach (var sl in slidersRgb) sl.Visible = rgb;
            Colocar(rgb);
        }

        // Si todas las pantallas llevan el mismo filtro se usa el filtro de pantalla completa de Windows
        // (mejor calidad, funciona con HDR); si son distintos, cada pantalla lo hace con su rampa gamma.
        void AplicarFiltros()
        {
            if (gamma.Count == 0) return;
            EstadoFiltro comun = EstadoDe(gamma[0].Dispositivo);
            foreach (var g in gamma) if (!comun.Igual(EstadoDe(g.Dispositivo))) { comun = null; break; }

            bool ok = true, recortado = false;
            if (comun != null && comun.Tipo != 0)
            {
                foreach (var g in gamma) g.PonerFiltro(1, 1, 1, false);
                ok = Filtros.Aplicar(comun);
            }
            else
            {
                Filtros.Quitar();
                foreach (var g in gamma)
                {
                    float r, gg, b; bool inv;
                    Filtros.Multiplicadores(EstadoDe(g.Dispositivo), out r, out gg, out b, out inv);
                    g.PonerFiltro(r, gg, b, inv);
                    if (g.FiltroRecortado) recortado = true;
                }
            }
            if (!ok) lblAviso.Text = "No se ha podido aplicar el filtro (¿está abierta la Lupa de Windows?).";
            else if (recortado) lblAviso.Text = "Windows limita el filtro en alguna pantalla. Ejecuta desbloquear_gamma.reg y reinicia.";
        }

        // Desplaza la parte de abajo cuando aparecen los 3 sliders RGB
        void Colocar(bool rgb)
        {
            int d = rgb ? G.S(66) : 0;
            SuspendLayout();
            foreach (var kv in abajo) kv.Key.Top = kv.Value + d;
            ClientSize = new Size(ClientSize.Width, G.S(688) + d);
            ResumeLayout();
        }

        protected override void SetVisibleCore(bool value)
        {
            if (ocultoAlInicio) { ocultoAlInicio = false; value = false; }
            base.SetVisibleCore(value);
        }

        void PonerInicio(bool on)
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RUN))
                {
                    if (on) k.SetValue("Brillo", "\"" + Application.ExecutablePath + "\" --bandeja");
                    else k.DeleteValue("Brillo", false);
                }
            }
            catch { lblAviso.Text = "No se ha podido cambiar el inicio con Windows."; }
        }

        // ---- Rueda del ratón sobre el icono de la bandeja
        void InstalarRueda()
        {
            try
            {
                var fw = typeof(NotifyIcon).GetField("window", BindingFlags.NonPublic | BindingFlags.Instance);
                var fi = typeof(NotifyIcon).GetField("id", BindingFlags.NonPublic | BindingFlags.Instance);
                if (fw != null && fi != null)
                {
                    trayHwnd = ((NativeWindow)fw.GetValue(tray)).Handle;
                    trayId = (uint)(int)fi.GetValue(tray);
                }
            }
            catch { }
            try
            {
                hookProc = RuedaHook; // guardamos la referencia para que el GC no la libere
                hook = Native.SetWindowsHookEx(14 /* WH_MOUSE_LL */, hookProc, Native.GetModuleHandle(null), 0);
            }
            catch { }
        }

        IntPtr RuedaHook(int n, IntPtr w, IntPtr l)
        {
            if (n >= 0 && (apagada || soltarPendiente != 0))
            {
                int msg = (int)w.ToInt64();
                var info = (Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(l, typeof(Native.MSLLHOOKSTRUCT));
                bool inyectado = (info.flags & 1) != 0; // LLMHF_INJECTED: lo generamos nosotros para despertar
                if (!inyectado)
                {
                    if (soltarPendiente != 0 && msg == soltarPendiente) { soltarPendiente = 0; return new IntPtr(1); }
                    if (apagada)
                    {
                        int soltar = 0;
                        switch (msg)
                        {
                            case 0x0201: soltar = 0x0202; break; // izquierdo
                            case 0x0204: soltar = 0x0205; break; // derecho
                            case 0x0207: soltar = 0x0208; break; // central
                            case 0x020B: soltar = 0x020C; break; // laterales
                        }
                        if (soltar != 0)
                        {
                            // Clic: despierta la pantalla sin que el clic llegue a ninguna ventana
                            soltarPendiente = soltar;
                            apagada = false;
                            BeginInvoke((MethodInvoker)Despertar);
                        }
                        return new IntPtr(1); // movimiento, rueda o clic: no pasan
                    }
                }
            }
            if (n >= 0 && w.ToInt64() == 0x020A /* WM_MOUSEWHEEL */ && trayHwnd != IntPtr.Zero)
            {
                try
                {
                    var d = (Native.MSLLHOOKSTRUCT)Marshal.PtrToStructure(l, typeof(Native.MSLLHOOKSTRUCT));
                    var id = new Native.NOTIFYICONIDENTIFIER { cbSize = (uint)Marshal.SizeOf(typeof(Native.NOTIFYICONIDENTIFIER)), hWnd = trayHwnd, uID = trayId };
                    Native.RECT r;
                    if (Native.Shell_NotifyIconGetRect(ref id, out r) == 0 &&
                        d.pt.x >= r.left && d.pt.x < r.right && d.pt.y >= r.top && d.pt.y < r.bottom)
                    {
                        short delta = (short)((d.mouseData >> 16) & 0xFFFF);
                        int paso = delta > 0 ? 5 : -5;
                        BeginInvoke((MethodInvoker)delegate { slider.Value += paso; });
                        return new IntPtr(1); // nos comemos el evento
                    }
                }
                catch { }
            }
            return Native.CallNextHookEx(hook, n, w, l);
        }

        // ---- Teclado: cualquier tecla sale del modo "apagada" (la propia tecla enciende la pantalla)
        void InstalarTeclado()
        {
            try
            {
                hookTecladoProc = TecladoHook;
                hookTeclado = Native.SetWindowsHookEx(13 /* WH_KEYBOARD_LL */, hookTecladoProc, Native.GetModuleHandle(null), 0);
            }
            catch { }
        }

        IntPtr TecladoHook(int n, IntPtr w, IntPtr l)
        {
            if (n >= 0 && apagada)
            {
                long msg = w.ToInt64();
                if (msg == 0x0100 || msg == 0x0104) // WM_KEYDOWN / WM_SYSKEYDOWN
                {
                    apagada = false;
                    BeginInvoke((MethodInvoker)QuitarCortinas);
                }
            }
            return Native.CallNextHookEx(hookTeclado, n, w, l);
        }

        void Despertar()
        {
            QuitarCortinas();
            // Un movimiento mínimo inyectado (ida y vuelta) enciende la pantalla
            Native.mouse_event(0x0001 /* MOUSEEVENTF_MOVE */, 1, 0, 0, UIntPtr.Zero);
            Native.mouse_event(0x0001, -1, 0, 0, UIntPtr.Zero);
            Native.PostMessage(Native.HWND_BROADCAST, Native.WM_SYSCOMMAND, new IntPtr(Native.SC_MONITORPOWER), new IntPtr(-1));
        }

        // ---- Apagar por inactividad
        void PonerUnidad(bool horas)
        {
            unidadHoras = horas;
            pMin.Seleccionado = !horas;
            pHoras.Seleccionado = horas;
        }

        void ComprobarInactividad()
        {
            if (!chkInactividad.Checked) { yaApagadaPorInactividad = false; return; }
            uint limite = (uint)numInactividad.Value * (unidadHoras ? 3600000u : 60000u);
            uint inactivo = Native.MsInactivo();
            if (chkRespetar.Checked)
            {
                uint ahora = Native.GetTickCount();
                if (Native.PantallaOcupada()) ultimaOcupacion = ahora;
                // el vídeo cuenta como actividad: el contador empieza cuando termina
                if (ultimaOcupacion != 0) inactivo = Math.Min(inactivo, unchecked(ahora - ultimaOcupacion));
            }
            if (inactivo < limite) { yaApagadaPorInactividad = false; return; }
            if (!yaApagadaPorInactividad && !apagada)
            {
                yaApagadaPorInactividad = true;
                ApagarYa();
            }
        }

        void CargarInactividad()
        {
            bool on = false, soloClic = true, horas = false, respetar = true; int valor = 15;
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(REG))
                    if (k != null)
                    {
                        on = Convert.ToInt32(k.GetValue("Inactividad", 0)) == 1;
                        valor = Convert.ToInt32(k.GetValue("InactividadValor", 15));
                        horas = Convert.ToInt32(k.GetValue("InactividadHoras", 0)) == 1;
                        soloClic = Convert.ToInt32(k.GetValue("SoloClic", 1)) == 1;
                        respetar = Convert.ToInt32(k.GetValue("RespetarVideo", 1)) == 1;
                    }
            }
            catch { }
            numInactividad.Value = Math.Max(1, Math.Min(999, valor));
            PonerUnidad(horas);
            chkInactividad.Checked = on;
            chkSoloClic.Checked = soloClic;
            chkRespetar.Checked = respetar;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int si = 1; DwmSetWindowAttribute(Handle, 20, ref si, 4);                // barra de título oscura
                int cap = G.Fondo.R | (G.Fondo.G << 8) | (G.Fondo.B << 16);
                DwmSetWindowAttribute(Handle, 35, ref cap, 4);                           // color de la barra (Win11)
                int borde = G.Borde.R | (G.Borde.G << 8) | (G.Borde.B << 16);
                DwmSetWindowAttribute(Handle, 34, ref borde, 4);                         // color del borde (Win11)
            }
            catch { }
            try { Native.RegisterPowerSettingNotification(Handle, ref Native.GUID_CONSOLE_DISPLAY_STATE, 0); } catch { }
        }

        // Windows avisa cuando la pantalla se enciende o se apaga. Si se enciende sola (por mover
        // el ratón) mientras la tenemos "apagada", la volvemos a apagar.
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x007E /* WM_DISPLAYCHANGE: se ha conectado/desconectado un monitor */ && iniciado)
                BeginInvoke((MethodInvoker)RedetectarEnUnRato);
            if (m.Msg == 0x0218 /* WM_POWERBROADCAST */ && m.WParam.ToInt64() == 0x8013 /* PBT_POWERSETTINGCHANGE */)
            {
                try
                {
                    int estado = Marshal.ReadInt32(m.LParam, 20); // POWERBROADCAST_SETTING.Data: 0 apagada, 1 encendida, 2 atenuada
                    if (estado == 1 && !apagada && iniciado)
                        BeginInvoke((MethodInvoker)RedetectarEnUnRato);
                    if (estado == 1 && apagada)
                        BeginInvoke((MethodInvoker)delegate
                        {
                            if (apagada)
                                Native.PostMessage(Native.HWND_BROADCAST, Native.WM_SYSCOMMAND, new IntPtr(Native.SC_MONITORPOWER), new IntPtr(2));
                        });
                }
                catch { }
            }
            base.WndProc(ref m);
        }

        void PonerCortinas()
        {
            QuitarCortinas();
            foreach (var sc in Screen.AllScreens)
            {
                var c = new Cortina(sc.Bounds);
                c.Show();
                cortinas.Add(c);
            }
            Cursor.Hide();
        }

        void QuitarCortinas()
        {
            if (cortinas.Count == 0) return;
            foreach (var c in cortinas) { c.Close(); c.Dispose(); }
            cortinas.Clear();
            Cursor.Show();
        }

        void MarcarPreset()
        {
            for (int i = 0; i < presets.Length; i++) pildoras[i].Seleccionado = slider.Value == presets[i];
        }

        void Inicializar()
        {
            Cursor = Cursors.WaitCursor;
            if (ControlWmi.Disponible()) hardware.Add(new ControlWmi());
            foreach (var d in ControlDdc.Detectar()) hardware.Add(d);
            AsignarWmi();
            ActualizarPantallas();
            Cursor = Cursors.Default;

            bool soft = false;
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(REG))
                    if (k != null) soft = Convert.ToInt32(k.GetValue("Software", 0)) == 1;
            }
            catch { }
            if (hardware.Count == 0) soft = true;

            chkSoftware.Checked = soft;
            CambiarModo();

            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(REG))
                    if (k != null)
                    {
                        // versión anterior: un solo filtro para todas
                        filtroBase = new EstadoFiltro
                        {
                            Tipo = Math.Max(0, Math.Min(Filtros.Nombres.Length - 1, Convert.ToInt32(k.GetValue("Filtro", 0)))),
                            Intensidad = Convert.ToInt32(k.GetValue("Intensidad", 60)),
                            R = Convert.ToInt32(k.GetValue("R", 100)), G = Convert.ToInt32(k.GetValue("G", 80)), B = Convert.ToInt32(k.GetValue("B", 60))
                        };
                        // por pantalla: "\\.\DISPLAY1=tipo,intensidad,r,g,b;..."
                        foreach (var par in Convert.ToString(k.GetValue("FiltrosPantallas", "")).Split(';'))
                        {
                            int igual = par.IndexOf('=');
                            if (igual > 0) filtros[par.Substring(0, igual)] = EstadoFiltro.Leer(par.Substring(igual + 1));
                        }
                    }
            }
            catch { }
            SincronizarFiltroUI();
            debounceFiltro.Stop();
            AplicarFiltros();

            int actual = -1;
            if (!soft)
                foreach (var c in hardware)
                {
                    int v = c.Leer();
                    if (v < 0) continue;
                    valores[c.Dispositivo] = v;
                    if (actual < 0 || (Screen.PrimaryScreen != null && string.Equals(c.Dispositivo, Screen.PrimaryScreen.DeviceName, StringComparison.OrdinalIgnoreCase))) actual = v;
                }
            if (actual < 0) actual = 100;
            slider.Value = Math.Max(0, Math.Min(100, actual));
            cabecera.Value = slider.Value;
            MarcarPreset();
            debounce.Stop();
            iniciado = true;
            if (soft) Aplicar(slider.Value);
        }

        void CambiarModo()
        {
            if (gamma.Count == 0 && hardware.Count == 0) return;
            var nombres = new List<string>();
            if (chkSoftware.Checked)
            {
                foreach (var g in gamma) nombres.Add(g.Nombre);
            }
            else
            {
                foreach (var g in gamma) if (TieneHardware(g.Dispositivo)) g.Restaurar();
                foreach (var c in hardware) nombres.Add(c.Nombre);
                foreach (var g in gamma) if (!TieneHardware(g.Dispositivo)) nombres.Add(g.Nombre); // sin DDC/CI: por software
            }
            lblInfo.Text = nombres.Count == 0
                ? "No se ha detectado ninguna pantalla con control de brillo por hardware. Activa la atenuación por software."
                : "Controlando: " + string.Join(", ", nombres.ToArray());
            cabecera.Subtitulo = pPantallas.Count > 0 ? "" : "1 pantalla";
            cabecera.Invalidate();
            lblAviso.Text = "";
            if (iniciado) Aplicar(slider.Value);
        }

        void Aplicar(int pct)
        {
            lblAviso.Text = "";
            btnReiniciar.Visible = false;
            foreach (var g in gamma) if (EnObjetivo(g.Dispositivo)) valores[g.Dispositivo] = pct;
            if (chkSoftware.Checked)
            {
                int limite = 0;
                foreach (var g in gamma) if (EnObjetivo(g.Dispositivo)) { g.Poner(pct); limite = Math.Max(limite, g.LimiteAplicado); }
                if (limite > pct)
                    lblAviso.Text = string.Format("Windows limita la atenuación por software al {0}%. Ejecuta desbloquear_gamma.reg y reinicia para bajar más.", limite);
            }
            else
            {
                var fallidas = PonerHardware(pct);
                if (fallidas.Count > 0)
                {
                    // Puede que Windows haya renovado la conexión con el monitor (tras apagarlo,
                    // suspender o reconectar): volvemos a detectarlo y reintentamos
                    RedetectarHardware();
                    fallidas = PonerHardware(pct);
                }
                // Pantallas sin control por hardware: atenuación por software
                foreach (var g in gamma) if (EnObjetivo(g.Dispositivo) && !TieneHardware(g.Dispositivo)) g.Poner(pct);
                if (fallidas.Count > 0)
                {
                    lblAviso.Text = "No ha aceptado el cambio: " + string.Join(", ", fallidas.ToArray()) + ".";
                    btnReiniciar.Visible = true;
                }
            }
            tray.Text = "Brillo: " + pct + "%";
        }

        // ---- Varias pantallas
        bool EnObjetivo(string disp)
        {
            return seleccion == null || string.Equals(disp, seleccion, StringComparison.OrdinalIgnoreCase);
        }

        bool TieneHardware(string disp)
        {
            foreach (var c in hardware) if (string.Equals(c.Dispositivo, disp, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // Si no se ha podido emparejar la pantalla del portátil, se asigna a una pantalla sin DDC/CI (o a la principal)
        void AsignarWmi()
        {
            foreach (var c in hardware)
            {
                var w = c as ControlWmi;
                if (w == null) continue;
                bool existe = false;
                foreach (var sc in Screen.AllScreens) if (string.Equals(sc.DeviceName, w.Dispositivo, StringComparison.OrdinalIgnoreCase)) existe = true;
                if (existe) continue;
                w.Dispositivo = Screen.PrimaryScreen != null ? Screen.PrimaryScreen.DeviceName : "";
                foreach (var sc in Screen.AllScreens)
                {
                    bool conDdc = false;
                    foreach (var h in hardware) if (h is ControlDdc && string.Equals(h.Dispositivo, sc.DeviceName, StringComparison.OrdinalIgnoreCase)) conDdc = true;
                    if (!conDdc) { w.Dispositivo = sc.DeviceName; break; }
                }
            }
        }

        static int NumeroPantalla(string disp)
        {
            string digitos = "";
            foreach (char ch in disp) if (char.IsDigit(ch)) digitos += ch;
            int n;
            return int.TryParse(digitos, out n) ? n : 0;
        }

        // Reconstruye el selector y la lista de atenuación por software si han cambiado las pantallas
        void ActualizarPantallas()
        {
            var pantallas = new List<Screen>(Screen.AllScreens);
            pantallas.Sort(delegate (Screen a, Screen b) { return NumeroPantalla(a.DeviceName).CompareTo(NumeroPantalla(b.DeviceName)); });
            var nombres = new List<string>();
            foreach (var sc in pantallas) nombres.Add(sc.DeviceName);
            string clave = string.Join("|", nombres.ToArray());
            if (clave == clavePantallas) return;
            clavePantallas = clave;

            gamma.Clear();
            foreach (var sc in pantallas) gamma.Add(new ControlGamma(sc.DeviceName));

            foreach (var p in pPantallas) { Controls.Remove(p); p.Dispose(); }
            pPantallas.Clear();
            if (seleccion != null && !nombres.Contains(seleccion)) seleccion = null;
            if (pantallas.Count > 1)
            {
                Func<float, int> S = G.S;
                int alto = S(26), gap = S(6), x = margen + anchoUtil;
                var lista = new List<KeyValuePair<string, string>>();
                lista.Add(new KeyValuePair<string, string>(null, "Todas"));
                foreach (var sc in pantallas) lista.Add(new KeyValuePair<string, string>(sc.DeviceName, NumeroPantalla(sc.DeviceName).ToString()));
                for (int i = lista.Count - 1; i >= 0; i--)
                {
                    string disp = lista[i].Key;
                    int w = disp == null ? S(58) : S(34);
                    x -= w;
                    var p = new Pildora(lista[i].Value) { Bounds = new Rectangle(x, S(22), w, alto) };
                    p.Font = new Font("Segoe UI Semibold", 9f);
                    p.Click += delegate { Seleccionar(disp); };
                    tips.SetToolTip(p, disp == null ? "Todas las pantallas" : DescribirPantalla(disp));
                    Controls.Add(p);
                    p.BringToFront();
                    pPantallas.Insert(0, p);
                    x -= gap;
                }
            }
            MarcarPantalla();
            if (iniciado)
            {
                // las rampas nuevas empiezan neutras: volvemos a poner brillo por software y filtros
                foreach (var g in gamma)
                {
                    int v;
                    if ((chkSoftware.Checked || !TieneHardware(g.Dispositivo)) && valores.TryGetValue(g.Dispositivo, out v)) g.Poner(v);
                }
                AplicarFiltros();
                SincronizarFiltroUI();
            }
            cabecera.Subtitulo = pPantallas.Count > 0 ? "" : "1 pantalla";
            cabecera.Invalidate();
        }

        string DescribirPantalla(string disp)
        {
            string txt = "Pantalla " + NumeroPantalla(disp);
            foreach (var c in hardware)
                if (string.Equals(c.Dispositivo, disp, StringComparison.OrdinalIgnoreCase)) { txt += " · " + c.Nombre; break; }
            foreach (var sc in Screen.AllScreens)
                if (sc.Primary && string.Equals(sc.DeviceName, disp, StringComparison.OrdinalIgnoreCase)) txt += " (principal)";
            return txt;
        }

        void MarcarPantalla()
        {
            for (int i = 0; i < pPantallas.Count; i++)
            {
                string disp = i == 0 ? null : gamma[i - 1].Dispositivo;
                pPantallas[i].Seleccionado = disp == seleccion;
            }
        }

        void Seleccionar(string disp)
        {
            seleccion = disp;
            MarcarPantalla();
            int v;
            if (disp != null && valores.TryGetValue(disp, out v))
            {
                sinAplicar = true;
                slider.Value = v;
                sinAplicar = false;
                cabecera.Value = v;
            }
            SincronizarFiltroUI();
            slider.Focus();
        }

        // Cierra la app limpiamente (guarda ajustes, quita filtros) y la vuelve a abrir
        void Reiniciar()
        {
            bool visible = Visible;
            saliendo = true;
            Close();
            try
            {
                System.Diagnostics.Process.Start(Application.ExecutablePath, "--reinicio" + (visible ? "" : " --bandeja"));
            }
            catch { }
        }

        // Envía el brillo a cada pantalla; si una falla, reintenta una vez (DDC/CI a veces está ocupado)
        List<string> PonerHardware(int pct)
        {
            var fallidas = new List<string>();
            foreach (var c in hardware)
            {
                if (!EnObjetivo(c.Dispositivo)) continue;
                if (c.Poner(pct)) continue;
                Thread.Sleep(80);
                if (!c.Poner(pct)) fallidas.Add(c.Nombre);
            }
            return fallidas;
        }

        void RedetectarHardware()
        {
            foreach (var c in hardware) { var d = c as ControlDdc; if (d != null) d.Liberar(); }
            hardware.Clear();
            if (ControlWmi.Disponible()) hardware.Add(new ControlWmi());
            foreach (var d in ControlDdc.Detectar()) hardware.Add(d);
            AsignarWmi();
            ActualizarPantallas();
            if (!chkSoftware.Checked)
            {
                var nombres = new List<string>();
                foreach (var c in hardware) nombres.Add(c.Nombre);
                lblInfo.Text = nombres.Count == 0 ? "No se ha detectado ninguna pantalla con control de brillo por hardware." : "Controlando: " + string.Join(", ", nombres.ToArray());
            }
        }

        // Tras encender la pantalla o conectar/desconectar un monitor, esperamos a que el monitor
        // esté listo y volvemos a detectarlo
        System.Windows.Forms.Timer timerRedetectar;
        void RedetectarEnUnRato()
        {
            if (timerRedetectar == null)
            {
                timerRedetectar = new System.Windows.Forms.Timer { Interval = 2500 };
                timerRedetectar.Tick += delegate { timerRedetectar.Stop(); RedetectarHardware(); };
            }
            timerRedetectar.Stop();
            timerRedetectar.Start();
        }

        void ApagarPantalla()
        {
            // Pequeña espera para que el movimiento del ratón del propio clic no la vuelva a encender
            var t = new System.Windows.Forms.Timer { Interval = 600 };
            t.Tick += delegate
            {
                t.Stop(); t.Dispose();
                ApagarYa();
            };
            t.Start();
        }

        void ApagarYa()
        {
            apagada = chkSoloClic.Checked;
            soltarPendiente = 0;
            if (apagada) PonerCortinas();
            Native.PostMessage(Native.HWND_BROADCAST, Native.WM_SYSCOMMAND, new IntPtr(Native.SC_MONITORPOWER), new IntPtr(2));
        }

        void Mostrar()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        void Guardar()
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(REG))
                {
                    k.SetValue("Software", chkSoftware.Checked ? 1 : 0);
                    k.SetValue("Filtro", filtroBase.Tipo);
                    k.SetValue("Intensidad", filtroBase.Intensidad);
                    k.SetValue("R", filtroBase.R); k.SetValue("G", filtroBase.G); k.SetValue("B", filtroBase.B);
                    var partes = new List<string>();
                    foreach (var kv in filtros) partes.Add(kv.Key + "=" + kv.Value);
                    k.SetValue("FiltrosPantallas", string.Join(";", partes.ToArray()));
                    k.SetValue("Inactividad", chkInactividad.Checked ? 1 : 0);
                    k.SetValue("InactividadValor", (int)numInactividad.Value);
                    k.SetValue("InactividadHoras", unidadHoras ? 1 : 0);
                    k.SetValue("SoloClic", chkSoloClic.Checked ? 1 : 0);
                    k.SetValue("RespetarVideo", chkRespetar.Checked ? 1 : 0);
                }
            }
            catch { }
        }

        static Icon CrearIcono()
        {
            var bmp = new Bitmap(64, 64);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (var p = new Pen(G.Oro, 6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    for (int i = 0; i < 8; i++)
                    {
                        double a = i * Math.PI / 4;
                        g.DrawLine(p, (float)(32 + Math.Cos(a) * 21), (float)(32 + Math.Sin(a) * 21), (float)(32 + Math.Cos(a) * 29), (float)(32 + Math.Sin(a) * 29));
                    }
                using (var b = new SolidBrush(G.Oro)) g.FillEllipse(b, 18, 18, 28, 28);
            }
            IntPtr h = bmp.GetHicon();
            Icon ic = (Icon)Icon.FromHandle(h).Clone();
            Native.DestroyIcon(h);
            bmp.Dispose();
            return ic;
        }
    }
}
