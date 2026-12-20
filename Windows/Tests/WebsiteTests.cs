// No service requests or user sessions. Feed deterministic pages to the real
// WebView2 pipeline, including subresource checks and client-side navigation.
partial class Hub
{
    async Task CheckWebsite()
    {
        base.Open(); await WaitUntil(() => ready && reconnected, 12000);
        using var host = new Form();
        using var browserView = new WebView2 { Dock = DockStyle.Fill };
        host.Controls.Add(browserView); host.Show();
        var env = await CoreWebView2Environment.CreateAsync(null, Env.PathOf("test-site"));
        await browserView.EnsureCoreWebView2Async(env);
        var core = browserView.CoreWebView2;
        var opts = JsonNode.Parse("""{"shorts":true,"dim":true,"clean":true,"sponsor":true,"autoNext":true,"ads":true,"skipIntro":true}""");
        var extras = new StreamExtras(Env.PathOf("www"), opts, new Uri("https://www.youtube.com/"));
        await extras.Attach(core);
        const string fixture = """
   <!DOCTYPE html><html><head><title>Fixture</title></head><body>
   <ytd-watch-flexy><div id="comments">Chat</div></ytd-watch-flexy>
   <ytd-rich-item-renderer id="short"><a href="/shorts/abcdefghijk">Short</a></ytd-rich-item-renderer>
   <div id="card" class="ytp-ce-element">Overlay</div>
   <button class="ytp-autonav-toggle-button" aria-checked="true" onclick="this.setAttribute('aria-checked','false')">Next</button>
   <button style="display:none" data-uia="player-skip-intro">Hidden</button>
   <button data-uia="player-skip-intro" onclick="this.textContent='Skipped'">Intro</button>
   <div id="side" class="right-column">Chat</div>
   <img src="https://ad.doubleclick.net/test.png">
   <video></video></body></html>
   """;
        bool blocked = false;
        core.WebResourceRequested += (_, e) =>
        {
            if (e.Request.Uri == "https://ad.doubleclick.net/test.png" && e.Response?.StatusCode == 403) blocked = true;
            if (e.Response == null) e.Response = env.CreateWebResourceResponse(new MemoryStream(Encoding.UTF8.GetBytes(fixture)), 200, "OK", "Content-Type: text/html");
        };
        async Task Navigate(string url)
        {
            var complete = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            void Done(object? sender, CoreWebView2NavigationCompletedEventArgs e) => complete.TrySetResult(e.IsSuccess);
            core.NavigationCompleted += Done;
            try { core.Navigate(url); Expect(await complete.Task.WaitAsync(TimeSpan.FromSeconds(10)), "Local website fixture"); }
            finally { core.NavigationCompleted -= Done; }
        }
        async Task Check(string js, string name)
        {
            for (int i = 0; i < 24; i++)
            {
                if (await core.ExecuteScriptAsync(js) == "true") { Expect(true, name); return; }
                await Task.Delay(150);
            }
            throw new IOException("Failed " + name);
        }
        await Navigate("https://www.youtube.com/watch?v=abcdefghijk");
        Expect(blocked, "Ad request blocked");
        await Check("['short','card','comments'].every(id=>getComputedStyle(document.getElementById(id)).display==='none')", "Shorts, overlays and distractions hidden");
        await Check("document.querySelector('button').ariaChecked==='false'", "Autoplay disabled");
        await core.ExecuteScriptAsync("Object.defineProperty(document.querySelector('video'),'videoWidth',{value:320})");
        extras.Picture(true, core);
        await Check("document.querySelector('video').clientWidth===innerWidth&&document.querySelector('video').clientHeight===innerHeight&&getComputedStyle(document.querySelector('button')).visibility==='hidden'", "Website PiP shows only the video");
        extras.Picture(false, core);
        await Check("getComputedStyle(document.querySelector('button')).visibility==='visible'", "Website controls return after PiP");
        await core.ExecuteScriptAsync("""
   var v=document.querySelector('video');
   Object.defineProperties(v,{duration:{value:120},currentTime:{value:11,writable:true},paused:{value:false}});
   window.__vibeSegments('abcdefghijk',[{videoID:'abcdefghijk',segments:[{actionType:'skip',category:'sponsor',segment:[10,19]}]}]);
   """);
        await Check("v.currentTime===19", "Sponsor skipped");
        await Navigate("https://www.netflix.com/watch/123");
        await Check("document.querySelector('button[data-uia]:last-of-type').textContent==='Skipped'", "Visible intro button selected");
        await Navigate("https://www.twitch.tv/channel");
        await Check("getComputedStyle(document.getElementById('side')).display==='none'", "Twitch focus mode");
        await Navigate("https://example.org/");
        await Check("getComputedStyle(document.getElementById('card')).display!=='none'&&typeof window.__vibeSegments==='undefined'", "Other websites unaffected");
    }
}
