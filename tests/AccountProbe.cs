using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;
using System.IO;
using System.Threading;

namespace NillyHub {
    internal static class AccountProbe {
        static T Get<T>(AccountDialog f,string id) {
            return (T)typeof(AccountDialog).GetField(id,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(f);
        }
        static void Click(AccountDialog f,string id) {
            Console.WriteLine("before "+id+" len="+Get<TextBox>(f,"input").Text.Length+" enabled="+Get<Button>(f,id).Enabled);
            Get<Button>(f,id).PerformClick(); Wait(f);
            Console.WriteLine("after "+id+" "+Get<Label>(f,"status").Text);
        }
        static void Wait(AccountDialog f) {
            for(int i=0;i<200;i++){
                Application.DoEvents();
                if(!Get<bool>(f,"pending")) return;
                Thread.Sleep(10);
            }
            throw new Exception("Timeout");
        }
        [STAThread] public static void Main(){
            try { Native.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string stored="";
            string mode=""; int calls=0;
            Func<string,Dictionary<string,string>,Dictionary<string,object>> stub=(action,d)=>{
                if(action=="google-status") return new Dictionary<string,object>{{"status","disabled"}};
                calls++; Console.WriteLine(action);
                var row=new Dictionary<string,object>();
                if(action=="request"){
                    mode=d["mode"];
                    if(d["email"]!="test@example.invalid" || (mode=="signup" && d["terms"]!="accepted"))throw new Exception();
                    row["status"]="sent";row["challenge"]="dummy";
                }else if(action=="logout"||action=="logout-all")row["status"]="signed_out";
                else if(action=="verify"&&d["code"]!="12345678")row["status"]="invalid_code";
                else{row["status"]="signed_in";row["email"]="test@example.invalid";row["role"]="admin";row["token"]=new string('b',64);row["scope"]=new string('c',64);}
                return row;
            };
            for(int i=0;i<2;i++)using(var f=new AccountDialog(i==0,1f,stored,(s,key)=>stored=s,stub)){
                f.StartPosition=FormStartPosition.Manual;
                f.Location=new Point(-5000,-5000);f.ShowInTaskbar=false;
                f.Show(); Wait(f);
                if(i==0){
                    using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(Point.Empty,f.Size));b.Save("account-login.png");}
                    Click(f,"signupTab");
                    using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(Point.Empty,f.Size));b.Save("account-signup.png");}
                    Get<TextBox>(f,"input").Text="test@example.invalid";Click(f,"submit");
                    if(calls!=0)throw new Exception("Consent required");
                    Get<CheckBox>(f,"accept").Checked=true;
                    using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(Point.Empty,f.Size));b.Save("account-probe.png");}
                    Click(f,"submit");
                    if(mode!="signup")throw new Exception("Signup");
                    Get<TextBox>(f,"input").Text="00000000";Click(f,"submit");
                    if(stored!="")throw new Exception("Wrong code");
                    Get<TextBox>(f,"input").Text="12345678";Click(f,"submit");
                    if(stored.Length!=64)throw new Exception("Verify");
                }else{
                    if(Get<string>(f,"email")!="test@example.invalid")throw new Exception("Restore");
                    if(Get<string>(f,"role")!="admin")throw new Exception("Admin role");
                    if(!Get<LinkLabel>(f,"adminAccounts").Visible)throw new Exception("Admin links");
                    Click(f,"submit");
                    if(stored!="")throw new Exception("Logout");
                    Get<TextBox>(f,"input").Text="test@example.invalid";Click(f,"submit");
                    if(mode!="login")throw new Exception("Login "+mode+" "+Get<Label>(f,"status").Text+" "+Get<Button>(f,"submit").Text);
                    Get<TextBox>(f,"input").Text="12345678";Click(f,"submit");
                    if(stored.Length!=64)throw new Exception("Login verification");
                }
            }
            Console.WriteLine("PASS signup, consent, invalid code, verification, restore, logout, login");
            } catch(Exception ex) {Console.WriteLine(ex.Message);Environment.ExitCode=1;}
        }
    }
}
