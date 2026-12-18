using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

internal static class PanelTheme
{
    internal static readonly Color Ink=Color.FromArgb(25,62,66), Teal=Color.FromArgb(17,108,103),
        Paper=Color.FromArgb(245,249,247), Muted=Color.FromArgb(74,100,105);

    // Fixed 96-DPI layouts. AutoScaleMode.Dpi enlarged labels that inherit
    // the form font a second time on scaled displays (150% -> 2.25x boxes),
    // clipping them off the dialog. Scale the boxes once and let GDI render
    // the point fonts at the monitor DPI.
    internal static void ScaleDpi(Form form)
    {
        float factor;
        using(var g=form.CreateGraphics()) factor=g.DpiX/96f;
        if(factor<=1.0001f && factor>=0.9999f) return;
        form.AutoScaleMode=AutoScaleMode.None;
        form.Scale(new SizeF(factor,factor));
    }

    // Keep native font sizes. If a scaled panel is taller than the working
    // area, let WinForms scroll focused controls into view, including Save.
    internal static void Fit(Form form,Rectangle area)
    {
        int height=Math.Min(form.Height,area.Height);
        int width=Math.Min(form.Width+(height<form.Height ? SystemInformation.VerticalScrollBarWidth : 0),area.Width);
        form.AutoScroll=true;
        form.Bounds=new Rectangle(area.Left+(area.Width-width)/2,area.Top+(area.Height-height)/2,width,height);
    }

    internal static void Style(Button button,bool selected)
    {
        button.FlatStyle=FlatStyle.Flat;
        button.UseVisualStyleBackColor=false;
        button.BackColor=selected ? Teal : Color.White;
        button.ForeColor=selected ? Color.White : Ink;
        button.FlatAppearance.BorderColor=selected ? Teal : Color.FromArgb(200,216,219);
        button.FlatAppearance.MouseOverBackColor=selected ? Color.FromArgb(12,93,89) : Color.FromArgb(224,240,236);
    }
}

internal sealed class WelcomeDialog : Form
{
    readonly ComboBox languages=new ComboBox { DropDownStyle=ComboBoxStyle.DropDownList };
    readonly Button fishing,settingsButton;
    bool fishingShown=true;
    Size fullSize;
    readonly Label fishingHint;
    readonly Bitmap banner;
    readonly Font heading;
    bool changing;

    // Check before FishingGame creates the first save. An existing profile
    // already has a save or settings, even if it predates this guide.
    internal static bool FirstLaunch(string directory)
    {
        foreach(string name in new[]{"fishing.json","fishing.json.bak","fishing.json.next",
            "scene.json","weather-location.json","language.txt","render.json","keep-rendering"})
            if(File.Exists(Path.Combine(directory,name))) return false;
        return true;
    }

    internal WelcomeDialog(Action<string> language,Action settings,Action fish,bool enabled)
    {
        SuspendLayout();
        AutoScaleMode=AutoScaleMode.None;
        Font=new Font(Ui.FontName,10F);
        BackColor=PanelTheme.Paper;
        ForeColor=PanelTheme.Ink;
        StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=MinimizeBox=false;
        AutoScroll=true;
        ClientSize=new Size(570,400);
        using(var stream=GetType().Assembly.GetManifestResourceStream("fishing-banner.jpg"))
        using(var image=new Bitmap(stream))
            banner=image.Clone(new Rectangle(0,0,image.Width,image.Height*7/10),image.PixelFormat);
        heading=new Font(Font.FontFamily,19F,FontStyle.Bold);
        var header=new Panel{Bounds=new Rectangle(0,0,570,112)};
        header.Paint+=delegate(object sender,PaintEventArgs e) {
            var bounds=header.ClientRectangle;
            if(bounds.IsEmpty) return;
            e.Graphics.DrawImage(banner,bounds);
            using(var wash=new LinearGradientBrush(bounds,Color.FromArgb(222,10,48,54),Color.FromArgb(6,10,48,54),0f))
                e.Graphics.FillRectangle(wash,bounds);
            TextRenderer.DrawText(e.Graphics,Ui.S("welcome.title"),heading,
                new Rectangle(bounds.Width/24,0,bounds.Width*9/10,bounds.Height),Color.White,
                TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
        };
        Controls.Add(header);
        Hint("welcome.tray",24,120,522,56);
        settingsButton=Link("tray.settings",183,settings);
        Hint("welcome.settings",209,176,338,66);
        fishing=Link("tray.fish",249,fish);
        fishingHint=Hint("welcome.fish",209,242,338,56);
        Hint("app.language",24,332,90,36);
        languages.SetBounds(118,336,159,32);
        languages.Items.AddRange(new object[]{"","简体中文","繁體中文","English"});
        languages.SelectedIndexChanged+=delegate {
            if(changing || languages.SelectedIndex<0) return;
            language(Ui.Codes[languages.SelectedIndex]);
            ApplyLanguage();
        };
        Controls.Add(languages);
        var done=new Button {Tag="welcome.done",Bounds=new Rectangle(364,330,181,40)};
        PanelTheme.Style(done,true);
        done.Click+=delegate { Close(); };
        Controls.Add(done);
        AcceptButton=CancelButton=done;
        Load+=delegate {
            fullSize=Size;
            PanelTheme.Fit(this,Screen.FromPoint(Cursor.Position).WorkingArea);
        };
        SetFishing(enabled);
        ApplyLanguage();
        ResumeLayout(true);
        PanelTheme.ScaleDpi(this);
    }
    internal void SetFishing(bool enabled)
    {
        if(fishingShown==enabled) return;
        SuspendLayout();
        fishingShown=enabled;
        fishing.Visible=fishingHint.Visible=enabled;
        int offset=(fishing.Top-settingsButton.Top)*(enabled ? 1 : -1);
        foreach(Control control in Controls)
            if(control==languages || control==AcceptButton || (string)control.Tag=="app.language") control.Top+=offset;
        if(fullSize.IsEmpty) Height+=offset;
        else
        {
            fullSize.Height+=offset;
            var area=Screen.FromControl(this).WorkingArea;
            Size=fullSize;
            if(Height>area.Height || Width>area.Width || !area.Contains(Bounds))
                PanelTheme.Fit(this,area);
        }
        ResumeLayout(true);
    }
    Label Hint(string key,int x,int y,int w,int h)
    {
        var label=new Label{Tag=key,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft,
            ForeColor=PanelTheme.Muted,Bounds=new Rectangle(x,y,w,h)};
        Controls.Add(label);
        return label;
    }
    Button Link(string key,int y,Action open)
    {
        var button=new Button{Tag=key,UseMnemonic=false,Bounds=new Rectangle(24,y,176,42)};
        PanelTheme.Style(button,false);
        button.Click+=delegate { Close(); open(); };
        Controls.Add(button);
        return button;
    }
    internal void ApplyLanguage()
    {
        Text=Ui.S("welcome.title");
        foreach(Control control in Controls)
            if(control.Tag is string) control.Text=Ui.S((string)control.Tag);
        changing=true;
        languages.AccessibleName=Ui.S("app.language");
        languages.Items[0]=Ui.S("app.system");
        languages.SelectedIndex=Array.IndexOf(Ui.Codes,Ui.Choice);
        changing=false;
        Invalidate(true);
    }
    protected override void Dispose(bool disposing)
    {
        bool release=disposing && !IsDisposed;
        base.Dispose(disposing);
        if(release) { banner.Dispose(); heading.Dispose(); }
    }
}
