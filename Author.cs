using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using R = System.Drawing.RectangleF;

partial class Drop
{
    enum AuthorPage { Menu, Contact, Support, Enlarged, Thanks }

    sealed partial class TrayGlass
    {
        const string Motto = "因为我的存在而让他人感到美好。";
        static readonly string[] Services = {"微信", "哔哩哔哩", "小红书号", "GitHub 邮箱", "抖音号"};
        static readonly string[] Accounts = {"Broken Motto", "BrokenMotto", "2295474041", "2108035037@qq.com", "Alchimista"};
        static readonly string[] Channels = {"微信支付", "支付宝"};
        readonly Bitmap[] qr = new Bitmap[2];
        AuthorPage page;
        int enlarged, copied = -1;
        Timer feedback;
        long started;
        bool copyError;
        float elapsed;
        int AuthorCount
        {
            get { return page == AuthorPage.Contact ? 6 : page == AuthorPage.Support ? 4 : page == AuthorPage.Enlarged ? 3 : 1; }
        }
        static Pen Stroke(Color color, float width)
        {
            return new Pen(color, width) {StartCap=LineCap.Round, EndCap=LineCap.Round, LineJoin=LineJoin.Round};
        }
        static GraphicsPath Heart(float u,float v,float r)
        {
            var h=new GraphicsPath();
            h.AddBezier(u,v+r*.91f,u-r*.35f,v+r*.64f,u-r,v+r*.26f,u-r,v-r*.31f);
            h.AddBezier(u-r,v-r*.31f,u-r,v-r*.92f,u-r*.33f,v-1.09f*r,u,v-.56f*r);
            h.AddBezier(u,v-.56f*r,u+r*.33f,v-1.09f*r,u+r,v-r*.92f,u+r,v-r*.31f);
            h.AddBezier(u+r,v-r*.31f,u+r,v+r*.26f,u+r*.35f,v+r*.64f,u,v+r*.91f);
            h.CloseFigure();return h;
        }
        void DisposeAuthor()
        {
            if(feedback!=null){feedback.Stop();feedback.Dispose();feedback=null;}
            for(int i=0;i<2;i++)if(qr[i]!=null){qr[i].Dispose();qr[i]=null;}
        }
        void SetPage(AuthorPage next)
        {
            if(feedback!=null) feedback.Stop();
            page=next;
            selected=downRow=-1;
            Cursor=Cursors.Default;
            if(page==AuthorPage.Thanks)
            {
                Text="感谢赞赏";
                BeginFeedback(16);
            }
            Repaint();
        }
        void BeginFeedback(int interval)
        {
            if(feedback==null){
                feedback=new Timer();
                feedback.Tick+=FeedbackTick;
            }
            feedback.Stop();
            feedback.Interval=interval;
            elapsed=0;
            started=owner.time.ElapsedMilliseconds;
            feedback.Start();
        }
        void FeedbackTick(object sender,EventArgs args)
        {
            if(IsDisposed||Disposing||feedback==null)return;
            elapsed=(owner.time.ElapsedMilliseconds-started)/1000f;
            if(page==AuthorPage.Contact)
            {
                feedback.Stop();copied=-1;copyError=false;
            } else if(elapsed>=1.62f) feedback.Stop();
            Repaint();
        }
        int HitAuthor(float u,float v)
        {
            if(page==AuthorPage.Thanks)
                return Math.Abs(u-panelWidth/2)<91 && v>=323 && v<=370 ? 0 : -1;
            if(u>=panelWidth-62 && u<=panelWidth-22 && v>=22 && v<=62) return AuthorCount-1;
            if(page==AuthorPage.Contact){
                if(u<27||u>panelWidth-27||v<130||v>=350) return -1;
                return (int)((v-130)/44);
            }
            if(page==AuthorPage.Support){
                if(v>=92 && v<=322 && u>=29 && u<=477)return u<253?0:1;
                if(v>=344&&v<=390&&u>=155&&u<=351)return 2;
            }
            if(page==AuthorPage.Enlarged){
                if((u>=98&&u<=408&&v>=71&&v<=375)||(u>=19&&u<109&&v>=21&&v<=62))return 0;
                if(v>=377&&v<409&&u>=157&&u<349)return 1;
            }
            return -1;
        }
        #if CHECKS
        // A test sink exercises the copy interaction without changing the desktop clipboard.
        public string copiedText;
#endif
        void CopyAccount(string value)
        {
#if CHECKS
            copiedText = value;
#else
            Clipboard.SetDataObject(value,true,2,35);
#endif
        }
        void AuthorAction(int i)
        {
            if(i<0||i>=AuthorCount) return;
            if(i==AuthorCount-1){Close();return;}
            if(page==AuthorPage.Contact){
                copyError=false;
                try { CopyAccount(Accounts[i]); }
                catch(ExternalException) { copyError=true; }
                copied=i;BeginFeedback(1600);Repaint();
            } else if(page==AuthorPage.Support&&i<2){
                enlarged=i;SetPage(AuthorPage.Enlarged);
            } else if(page==AuthorPage.Enlarged&&i==0){
                SetPage(AuthorPage.Support);
            } else if(page==AuthorPage.Support||page==AuthorPage.Enlarged) {
                // A voluntary acknowledgement only. No transaction tracking or entitlement.
                SetPage(AuthorPage.Thanks);
            }
        }
        void Chip(Graphics g,float x,float y,float width,float height,Color c)
        {
            using(var path=Round(x,y,width,height,height/2))
            using(var brush=new SolidBrush(c))g.FillPath(brush,path);
        }
        void CloseGlyph(Graphics g,Color ink)
        {
            float right=panelWidth-42;
            if(selected==AuthorCount-1) Oval(g,Color.FromArgb(dim?42:148,Color.White),right-14,28,28);
            using(var p=Stroke(ink,1.55f)){
                g.DrawLine(p,right-4.6f,37.4f,right+4.6f,46.6f);
                g.DrawLine(p,right+4.6f,37.4f,right-4.6f,46.6f);
            }
        }
        void DrawAuthor(Graphics g,Color ink)
        {
            if(page==AuthorPage.Thanks){DrawThanks(g,ink);return;}
            CloseGlyph(g,ink);
            if(page==AuthorPage.Contact)DrawContacts(g,ink);
            else if(page==AuthorPage.Support)DrawSupport(g,ink);
            else DrawLarge(g,ink);
        }
        void DrawContacts(Graphics g,Color ink)
        {
            Color accent=Accent(dim);
            Label(g,"联系作者",194,42,16,ink);
            Label(g,"Broken Motto",194,78,23,ink,"Segoe UI Semibold");
            Label(g,Motto,194,107,14,Color.FromArgb(216,ink));
            for(int i=0;i<Services.Length;i++){
                float y=152+i*44;
                bool over=selected==i;
                Color tint=over?accent:ink;
                if(over)Chip(g,25,y-20,338,40,Color.FromArgb(dim?37:125,Color.White));
                using(var pen=Stroke(Color.FromArgb(34,ink),.9f))
                    if(i>0&&!over&&selected!=i-1)g.DrawLine(pen,40,y-22,348,y-22);
                Label(g,Services[i],79,y,13.5f,Color.FromArgb(226,tint));
                Label(g,Accounts[i],219,y,15.5f,tint,"Segoe UI Semibold");
                using(var p=Stroke(i==copied&&!copyError?accent:Color.FromArgb(165,tint),1.35f)){
                    if(i==copied&&!copyError){
                        g.DrawLines(p,new[]{new PointF(327,y),new PointF(332,y+4),new PointF(340,y-5)});
                    }else{
                        using(var box=Round(330,y-3,9,10,2))g.DrawPath(p,box);
                        g.DrawLines(p,new[]{new PointF(327,y+3),new PointF(327,y-6),new PointF(335,y-6)});
                    }
                }
            }
            Label(g,copied<0?"点击任一行，复制联系方式":copyError?"剪贴板正忙，请再试一次":"已复制"+Services[copied],
                194,379,13.5f,copied<0?Color.FromArgb(182,ink):accent);
        }
        void DrawCode(Graphics g,int i,float x,float y,float side)
        {
            if(qr[i]==null){
                using(var src=typeof(Drop).Assembly.GetManifestResourceStream(i==0?"Wechat.png":"Alipay.png"))
                using(var image=new Bitmap(src))
                    qr[i]=new Bitmap(image);
            }
            Rectangle whole=i==0?new Rectangle(325,411,652,652):new Rectangle(171,633,917,917);
            // Preserve the unmodified symbol and avatar. The quiet zone is opaque white,
            // even over a dark or multicolored desktop. Keep all four corners square.
            int margin=i==0?49:75;
            int modules=i==0?45:41;
            var state=g.Save();
            g.ResetTransform();
            float pixels=side*dpi;
            float u=(x+side/2)*dpi,v=(y+side/2)*dpi;
            int symbol=(int)Math.Round((whole.Width-2*margin)*pixels/whole.Width);
            if(i==1 && side==197)symbol=(int)Math.Round(165*dpi);
            symbol=Math.Max(symbol,modules*2);
            int left=(int)Math.Round(u-symbol*.5f),top=(int)Math.Round(v-symbol*.5f);
            int pad=(int)Math.Ceiling(symbol*4.0/modules);
            g.FillRectangle(Brushes.White,left-pad,top-pad,symbol+2*pad,symbol+2*pad);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(qr[i],new Rectangle(left,top,symbol,symbol),
                new Rectangle(whole.X+margin,whole.Y+margin,whole.Width-2*margin,whole.Height-2*margin),GraphicsUnit.Pixel);
            g.Restore(state);
        }
        void DrawSupport(Graphics g,Color ink)
        {
            Label(g,"赞赏作者",253,42,17,ink);
            Label(g,"自愿支持  ·  点击收款码可放大",253,72,13.6f,Color.FromArgb(205,ink));
            for(int i=0;i<2;i++){
                float x=42+225*i;
                using(var path=Round(x-7,101,211,211,16))
                using(var outline=Stroke(i==0?C("12B874"):C("2885FF"),2.4f)){
                    g.FillPath(Brushes.White,path);
                    if(selected==i)g.DrawPath(outline,path);
                }
                DrawCode(g,i,x,108,197);
                Label(g,Channels[i],x+98.5f,330,14,ink);
                Oval(g,i==0?C("08BA6F"):C("1780FE"),x+(i==0?56:63),326,8);
            }
            DrawButton(g,"我已赞赏",366,selected==2);
        }
        void DrawButton(Graphics g,string s,float y,bool over)
        {
            Chip(g,panelWidth/2-95,y-19,190,38,dim?
                Color.FromArgb(over?245:210,C("B6E6FF")):Color.FromArgb(over?255:225,C("195F9F")));
            Label(g,s,panelWidth/2,y,15,dim?C("082438"):Color.White);
        }
        void DrawLarge(Graphics g,Color ink)
        {
            Label(g,"返回",68,42,14,selected==0?Accent(dim):ink);
            using(var pen=Stroke(selected==0?Accent(dim):ink,1.6f)) g.DrawLines(pen,new[]{new PointF(43,37),new PointF(38,42),new PointF(43,47)});
            Label(g,Channels[enlarged],253,42,17,ink);
            using(var path=Round(96,63,314,314,21))g.FillPath(Brushes.White,path);
            DrawCode(g,enlarged,101,68,304);
            Label(g,"我已赞赏",253,392,selected==1?16:14.5f,Accent(dim));
        }
        void DrawThanks(Graphics g, Color ink)
        {
            var accent=Accent(dim);
            float t=elapsed;
            float k=Math.Min(1,t/.43f);
            float progress=1-(float)Math.Pow(1-k,3);
            for(int i=0;i<3;i++){
                float f=(t-.18f*i)/1.26f;
                if(f<0||f>1)continue;
                float r=52+120*(float)Math.Sqrt(f);
                using(var p=Stroke(Color.FromArgb((int)(170*(1-f)),accent),1+1.4f*(1-f)))
                    g.DrawEllipse(p,253-r,158-r*.31f,2*r,.62f*r);
            }
            float bob=14*(float)(Math.Sin(t*13)*Math.Exp(-3.1*t));
            float y=125+32*(1-progress)-bob;
            float r0=12+19*progress;
            using(var path=Heart(253,y,r0))
            using(var sheen=new LinearGradientBrush(new R(218,y-37,69,74),C("7DE7EE"),C("1676E5"),68)){
                g.FillPath(sheen,path);
                using(var pen=Stroke(Color.FromArgb(190,Color.White),2.3f))g.DrawArc(pen,253-.78f*r0,y-.66f*r0,.69f*r0,.72f*r0,192,85);
            }
            Label(g,"谢谢你的赞赏",253,221,24,ink);
            Label(g,"愿你专注时有所收获，休息时也心安。",253,267,15,Color.FromArgb(213,ink));
            DrawButton(g,"回到泊时钟",346,selected==0);
        }
    }
}
