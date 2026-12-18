using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed class WeatherDialog : Form
{
    private readonly DesktopWeather weather;
    private readonly TextBox query = new TextBox { MaxLength = 80, AutoSize = false };
    private readonly ListBox results = new ListBox { IntegralHeight=false, HorizontalScrollbar=true };
    private readonly Label status = new Label { UseMnemonic=false };
    private readonly CheckBox online = new CheckBox();
    private readonly Button search = new Button(), nearby = new Button(), apply = new Button(), clear = new Button();
    private bool busy;
    internal Action CloseRequested;
    internal Form DialogOwner;
    private readonly Func<Task<WeatherCity[]>> locateCities;
    private readonly Action openPrivacy;

    private void OpenPrivacy()
    {
        try { Process.Start(new ProcessStartInfo("ms-settings:privacy-location") { UseShellExecute=true }); }
        catch (Exception e)
        {
            if (!(e is System.ComponentModel.Win32Exception || e is InvalidOperationException)) throw;
            status.Text=Ui.S("location.manualSettings");
        }
    }

    private void PermissionHelp()
    {
        using (var prompt = new Form {
            Text=Ui.S("location.title"),
            Name="LocationPermission", StartPosition=FormStartPosition.CenterParent, Font=Font,
            FormBorderStyle=FormBorderStyle.FixedDialog, ShowInTaskbar=false,
            AutoScaleMode=AutoScaleMode.None,
            BackColor=BackColor, ForeColor=ForeColor, MaximizeBox=false, MinimizeBox=false,
            ClientSize=new Size(460,222) })
        {
            prompt.SuspendLayout();
            var title=new Label { Text=Ui.S("location.heading"),
                AutoSize=false, Bounds=new Rectangle(19,15,428,32) };
            using (var heading=new Font(Font.FontFamily,12,FontStyle.Bold))
            {
                title.Font=heading;
                var explanation=new Label { Bounds=new Rectangle(19,54,422,110),
                    Text=Ui.S("location.help") };
                var cancel=new Button { Name="ManualSearch",Text=Ui.S("location.manual"),
                    DialogResult=DialogResult.Cancel,Bounds=new Rectangle(18,170,177,36) };
                var open=new Button { Name="OpenPrivacy", Text=Ui.S("location.settings"),
                    BackColor=Color.FromArgb(15,107,101), ForeColor=Color.White, FlatStyle=FlatStyle.Flat,
                    DialogResult=DialogResult.OK, Bounds=new Rectangle(218,170,224,36) };
                prompt.Controls.AddRange(new Control[]{title,explanation,cancel,open});
                prompt.Load+=delegate {
                    var area=Screen.FromControl(this).WorkingArea;
                    if(!area.Contains(prompt.Bounds)) PanelTheme.Fit(prompt,area);
                };
                prompt.AcceptButton=open;
                prompt.CancelButton=cancel;
                prompt.ResumeLayout(true);
                PanelTheme.ScaleDpi(prompt);
                if (prompt.ShowDialog(DialogOwner ?? this)==DialogResult.OK) openPrivacy();
            }
        }
    }

    private void Place(Control c, string text, int x, int y, int width, int height)
    {
        if(text.StartsWith("weather.")) { c.Tag=text; c.Text=Ui.S(text); }
        else c.Text=text;
        c.SetBounds(x,y,width,height);
        Controls.Add(c);
    }

    internal WeatherDialog(DesktopWeather weather, Func<Task<WeatherCity[]>> locate=null, Action privacy=null, bool embed=false)
    {
        this.weather = weather;
        locateCities=locate ?? WindowsLocation.Nearby;
        openPrivacy=privacy ?? OpenPrivacy;
        SuspendLayout();
        if (embed)
        {
            TopLevel = false;
            ShowInTaskbar = false;
        }
        Text = Ui.S("weather.title");
        Font = new Font(Ui.FontName, 10F);
        BackColor = PanelTheme.Paper;
        ForeColor = PanelTheme.Ink;
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(568,508);
        FormBorderStyle = embed ? FormBorderStyle.None : FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterScreen;
        MaximizeBox = MinimizeBox = false;
        AutoScroll = !embed;
        if (!embed) Load+=delegate { PanelTheme.Fit(this,Screen.FromPoint(Cursor.Position).WorkingArea); };
        status.AutoEllipsis=true;
        Place(status,"",20,14,528,49);
        Place(query,"",20,66,232,32);
        Place(search,"weather.search",260,66,86,32);
        nearby.Name="Locate";
        Place(nearby,"weather.locate",354,66,194,32);
        Place(results,"",20,106,528,139);
        Place(new Label(),"weather.help",20,254,528,50);
        Place(online,"weather.online",20,303,528,27);
        online.Checked = weather.Online;
        Place(new Label(),"weather.privacy",20,336,528,71);
        Link("weather.terms","https://docs.api.met.no/doc/TermsOfService",20,98);
        Link("weather.policy","https://www.met.no/en/About-us/privacy",120,90);
        Link("MET Norway + GeoNames · CC BY 4.0","https://creativecommons.org/licenses/by/4.0/",216,327);
        Place(clear,"weather.clear",20,450,202,37);
        Place(apply,"weather.save",317,450,231,37);
        foreach(var button in new[]{search,nearby,clear,apply}) PanelTheme.Style(button,button==apply);
        AcceptButton = search;
        query.TextChanged += delegate { results.Items.Clear(); Buttons(); };
        search.Click += async delegate { await Find(false); };
        nearby.Click += async delegate { await Find(true); };
        apply.Click += delegate { Save(results.SelectedItem as WeatherCity ?? weather.City); };
        clear.Click += delegate { Save(null); };
        results.SelectedIndexChanged += delegate { Buttons(); };
        weather.Changed += ShowWeather;
        FormClosed += delegate { weather.Changed -= ShowWeather; };
        Disposed += delegate { weather.Changed -= ShowWeather; };
        ApplyLanguage();
        Buttons();
        ResumeLayout(true);
        PanelTheme.ScaleDpi(this);
        // TextBoxBase scales its height differently from buttons; align exactly.
        query.Top=search.Top;
        query.Height=search.Height;
    }

    private void Dismiss()
    {
        if (CloseRequested != null) CloseRequested();
        else Close();
    }

    internal bool HandleKey(Keys key)
    {
        if(key==Keys.Escape) { Dismiss(); return true; }
        if(key==Keys.Enter && results.Focused && apply.Enabled) { apply.PerformClick(); return true; }
        return false;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys key)
    {
        if(HandleKey(key)) return true;
        return base.ProcessCmdKey(ref msg,key);
    }

    private void Link(string text, string url,int x,int width)
    {
        var link = new LinkLabel { LinkColor=Color.Teal };
        Place(link,text,x,410,width,30);
        link.LinkClicked += delegate {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute=true }); }
            catch (System.ComponentModel.Win32Exception) { MessageBox.Show(this,url); }
        };
    }

    private void Buttons()
    {
        query.Enabled = search.Enabled = nearby.Enabled = !busy;
        clear.Enabled = !busy && weather.City != null;
        apply.Enabled = !busy && (results.SelectedItem != null || (results.Items.Count == 0 && query.Text.Trim().Length == 0 && weather.City != null));
    }

    internal void ApplyLanguage()
    {
        Text=Ui.S("weather.title");
        foreach(Control c in Controls) if(c.Tag is string) c.Text=Ui.S((string)c.Tag);
        query.AccessibleName=Ui.S("weather.search");
        results.AccessibleName=Ui.S("weather.select");
        results.BeginUpdate();
        try
        {
            int selected=results.SelectedIndex;
            for(int i=0;i<results.Items.Count;i++)
            {
                var city=(WeatherCity)results.Items[i];
                city.ApplyLanguage();
                results.Items[i]=city;
            }
            results.SelectedIndex=selected;
        }
        finally { results.EndUpdate(); }
        if(busy) status.Text=Ui.S("weather.finding");
        else if(results.Items.Count>0) status.Text=Ui.S("weather.select");
        else ShowWeather();
    }

    private void ShowWeather()
    {
        if (busy || IsDisposed || results.Items.Count > 0) return;
        var now = DateTimeOffset.UtcNow;
        var forecast = weather.At(now);
        var city = weather.City;
        string place = city == null ? Ui.S("weather.none") : city.ToString();
        status.Text = place + "   ·   " + weather.CityTime(now).ToString("t",Ui.Culture) + "\n" +
            forecast.current.Description + "   ·   " + weather.Source(forecast) +
            (forecast.FromMet ? "   ·   " + Ui.S("weather.fetched") +
                weather.CityTime(DateTimeOffset.FromUnixTimeSeconds(forecast.Updated)).ToString("g",Ui.Culture) :
                weather.Failed ? Ui.S("weather.retry") : weather.Online ? Ui.S("weather.pending") : "");
    }

    private async Task Find(bool locate)
    {
        if (busy) return;
        if (locate) Activate();
        string text = query.Text.Trim();
        if (!locate && text.Length == 0) { query.Focus(); return; }
        busy = true;
        results.Items.Clear();
        Buttons();
        status.Text = Ui.S("weather.finding");
        try
        {
            var cities = locate ? await locateCities() : await weather.FindCities(text);
            if (IsDisposed) return;
            foreach(var city in cities) city.ApplyLanguage();
            results.Items.AddRange(cities);
            status.Text = cities.Length == 0 ? Ui.S("weather.empty") :
                Ui.S("weather.select");
        }
        catch (Exception e)
        {
            if (IsDisposed) return;
            if (locate && (e is UnauthorizedAccessException || e.HResult == unchecked((int)0x800704EC)))
            {
                status.Text=Ui.S("weather.denied");
                PermissionHelp();
            }
            else status.Text = locate ?
                Ui.S("weather.unavailable") :
                Ui.S("weather.indexError");
        }
        finally { busy = false; if (!IsDisposed) Buttons(); }
    }

    private void Save(WeatherCity city)
    {
        try { weather.SetCity(city,online.Checked); Dismiss(); }
        catch (Exception error)
        {
            if (!(error is IOException || error is UnauthorizedAccessException || error is ArgumentException)) throw;
            status.Text = Ui.S("weather.saveError");
        }
    }
}
