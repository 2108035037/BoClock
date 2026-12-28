using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

partial class Drop
{
    sealed partial class TrayGlass
    {
        static void SaveCard(TrayGlass m, string file, bool dark)
        {
            using(var image=new Bitmap(m.Width,m.Height,PixelFormat.Format32bppPArgb)){
                using(var g=Graphics.FromImage(image))
                using(var b=new LinearGradientBrush(new Rectangle(0,0,m.Width,m.Height),
                    dark?C("103447"):C("CCEAF7"),dark?C("142046"):C("FFF3DF"),58))
                {
                    g.FillRectangle(b,0,0,m.Width,m.Height);
                    using(var s=new SolidBrush(dark?C("164B6D"):C("9BD8EB")))
                        g.FillEllipse(s,m.Width/4,m.Height/2,m.Width,m.Height*2);
                }
                if(m.card==null)m.Prepare(image);
                using(var g=Graphics.FromImage(image))m.DrawMenu(g);
                image.Save(file+".png");
            }
        }
        public static void VerifyAuthors(Drop d){
            using(var m=new TrayGlass(d,1)){
                for(int i=0;i<Rows;i++)Check(m.HitRow(new Point(50,RowY(i)))==i);
                Check(m.labels[4]=="联系作者" && m.labels[5]=="赞赏作者" && m.labels[6]=="退出泊时钟");
            }
            foreach(float dpi in new[]{1f,1.5f}){
                using(var author=new TrayGlass(d,dpi,AuthorPage.Contact)){
                    for(int i=0;i<5;i++)
                        Check(author.HitRow(new Point((int)(186*dpi),(int)((152+44*i)*dpi)))==i);
                    Check(author.HitAuthor(347,42)==5);
                    SaveCard(author,dpi==1?"Contact":"Contact150",dpi==1);
                }
                using(var pay=new TrayGlass(d,dpi,AuthorPage.Support)){
                    SaveCard(pay,dpi==1?"Support":"Support150",false);
                    Check(pay.HitAuthor(100,200)==0&&pay.HitAuthor(370,155)==1&&pay.HitAuthor(253,366)==2);
                    Check(pay.HitAuthor(458,42)==3&&pay.HitAuthor(10,20)==-1);
                    for(int i=0;i<2;i++){
                        pay.AuthorAction(i);
                        Check(pay.page==AuthorPage.Enlarged&&pay.enlarged==i);
                        SaveCard(pay,"Enlarged"+i+(dpi==1?"":"-150"),false);
                        if(i==0){
                            Message m=new Message();
                            Check(pay.ProcessCmdKey(ref m, Keys.Escape));
                        } else pay.AuthorAction(0);
                        Check(pay.page==AuthorPage.Support);
                    }
                    pay.AuthorAction(2);
                    Check(pay.page==AuthorPage.Thanks&&pay.feedback.Enabled);
                    pay.elapsed=.47f;
                    SaveCard(pay,dpi==1?"Thanks":"Thanks150",false);
                    pay.started-=2200;
                    pay.FeedbackTick(null,EventArgs.Empty);
                    Check(!pay.feedback.Enabled);
                }
            }
            var work=d.area;
            var at=new Point(work.Right-3,work.Bottom-4);
            var msg=new Message();
            d.clock.Reset();
            long start=d.time.ElapsedMilliseconds;
            d.clock.Toggle(start);
            for(int i=4;i<=5;i++){
                d.OpenTray(at);
                var tray=d.trayPopup;
                var click=new MouseEventArgs(MouseButtons.Left,1,70,RowY(i),0);
                tray.OnMouseDown(click);
                tray.OnMouseUp(click);
                var next=d.trayPopup;
                Check(tray.IsDisposed&&next!=tray&&next.Visible&&next.opening==at&&work.Contains(next.Bounds));
                Check(next.page==(i==4?AuthorPage.Contact:AuthorPage.Support));
                #if CHECKS
                if(i==4){
                    for(int j=0;j<5;j++){
                        var tap=new MouseEventArgs(MouseButtons.Left,1,200,152+j*44,0);
                        next.OnMouseDown(tap);next.OnMouseUp(tap);
                        Check(next.copied==j&&next.copiedText==Accounts[j]&&!next.copyError);
                    }
                }
#endif
                if(i==5){
                    next.ProcessCmdKey(ref msg,Keys.Tab);
                    next.ProcessCmdKey(ref msg,Keys.Enter);
                    Check(next.page==AuthorPage.Enlarged);
                    next.ProcessCmdKey(ref msg,Keys.Escape);
                    next.ProcessCmdKey(ref msg,Keys.Down);
                    next.ProcessCmdKey(ref msg,Keys.Down);
                    next.ProcessCmdKey(ref msg,Keys.Down);
                    next.ProcessCmdKey(ref msg,Keys.Enter);
                    Check(next.page==AuthorPage.Thanks);
                }
                next.ProcessCmdKey(ref msg,Keys.Escape);
                Check(next.IsDisposed && d.clock.running && !d.clock.off);
            }
            Check(!d.clock.Tick(start+1600) && d.clock.left==1498400);
            d.clock.Reset();
        }
    }
}
