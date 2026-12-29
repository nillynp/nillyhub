using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;
using System.Threading;
namespace NillyHub {
    internal static class GoogleDialogProbe {
        [STAThread] public static int Main(){
            Native.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            int calls=0;
            using(var f=new AccountDialog(true,1f,"",(s,key)=>{throw new Exception();},(action,d)=>{
                if(action!="google-status"){calls++; throw new Exception("Unexpected action");}
                try {var r=HubIdentity.Post(action,d);Console.WriteLine(r["status"]);return r;}catch(Exception ex){Console.WriteLine(ex.GetType().Name+" "+ex.Message);throw;}
            })){
                f.StartPosition=FormStartPosition.Manual;
                f.Location=new Point(-5000,-5000);f.ShowInTaskbar=false;
                f.Show();
                Func<string,Button> button=id=>(Button)typeof(AccountDialog).GetField(id,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(f);
                var g=button("google");
                for(int i=0;i<1900&&!g.Visible;i++){Application.DoEvents();Thread.Sleep(10);}
                foreach(string mode in new[]{"login","signup"}){
                    button(mode+"Tab").PerformClick();Application.DoEvents();
                    Console.WriteLine("Visible "+g.Visible+" enabled "+g.Enabled+" bounds "+g.Bounds+" client "+f.ClientRectangle);if(!g.Visible||!g.Enabled||!f.ClientRectangle.Contains(g.Bounds)||g.Bounds.IntersectsWith(button("submit").Bounds))return 1;
                    using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(Point.Empty,f.Size));b.Save("google-"+mode+".png");}
                }
                g.PerformClick();Application.DoEvents();
                if(calls!=0)return 2;
            }
            Console.WriteLine("PASS live google-status, login, signup, consent required");
            return 0;
        }
    }
}
