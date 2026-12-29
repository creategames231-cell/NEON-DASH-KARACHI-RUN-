# Press a button in a message box of one Unity Editor: dialog.ps1 <editor pid> <button label>
param([int]$EditorPid, [string]$Label)
Add-Type @'
using System; using System.Text; using System.Runtime.InteropServices; using System.Collections.Generic;
public static class W {
  public delegate bool P(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] public static extern bool EnumWindows(P p, IntPtr l);
  [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr h, P p, IntPtr l);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  static string T(IntPtr h){var s=new StringBuilder(256);GetWindowText(h,s,256);return s.ToString();}
  static string C(IntPtr h){var s=new StringBuilder(256);GetClassName(h,s,256);return s.ToString();}
  public static string Press(uint want,string label){var o="";
    EnumWindows((h,l)=>{uint p;GetWindowThreadProcessId(h,out p); if(p==want&&C(h)=="#32770"){o+="["+T(h)+"] ";EnumChildWindows(h,(c,m)=>{var t=T(c).Replace("&","");if(C(c)=="Button"){o+=t+"; ";if(t==label){PostMessage(c,0x00F5,IntPtr.Zero,IntPtr.Zero);o+="(pressed) ";}}return true;},IntPtr.Zero);}return true;},IntPtr.Zero);return o;}
}
'@
[W]::Press($EditorPid, $Label)
