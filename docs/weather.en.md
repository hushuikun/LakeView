# LakeView user guide

## Start and choose a language

Run `LakeView.exe` on 64-bit Windows with .NET Framework 4.8. Press **Win + D** to see the lake. Open the tray menu by right-clicking the teal mountain icon. **Exit LakeView** restores the desktop.

Choose **Language / 语言 / 語言** and select **English**, **简体中文**, **繁體中文** or **System default**. LakeView uses English for other system languages. A change takes effect immediately and is remembered. It keeps your city, forecast choice, scene preview and fishing progress. Old catches retain the original spelling of the location.

## Weather and location

Right-click the LakeView tray icon and choose **Weather & location**. Search for a town by its local name or an alias. Select a result, then save. For nearby results, choose **Use Windows location**. This one-time lookup is optional. If Windows denies access, choose **Open location settings** to enable Location services and desktop app access, then return and try again. You can also choose **Search manually**. The desktop app does not save or transmit your device coordinates.

**Offline by default.** LakeView uses an adapted GeoNames index and Windows time zone rules. Local simulation varies by time, season and latitude. It also works when you leave the city blank.

**Online forecasts.** Check the forecast box and save to connect directly to MET Norway. The service logs your IP and the selected city centre coordinates rounded to two decimals in Norway. Uncheck and save to stop future requests. Clearing your city does not erase existing local forecast caches or catch history.

LakeView interpolates wind, clouds and temperature between hourly forecasts. It uses cached forecasts when available and falls back to a simulated sky offline. Conditions may differ from actual observations. Forecast requests for the same location are spaced at least three hours apart and respect the provider’s cache lifetime. A fixed weather override pauses requests.

## Customize the view

Choose **Customize scene**. Time, weather and season can follow real conditions independently.

- **Time** — Leave **Live time** checked for the local time in your city. Drag the slider or enter a 24-hour time to hold the sky at that minute of the current day. Clouds, waves and wildlife keep moving.
- **Weather** — Select clear, cloudy, overcast, fog, rain, thunderstorm or snow. **Auto** uses the current forecast or offline simulation. Lightning is animated without sound.
- **Season** — Change the local foliage, snow cover and fishing conditions. Seasons leave the astronomical date unchanged.
- **Waterscape** — Keep the mountain **Lake** (default), or choose **Wide river** for the long bridge, **Stream** for a wooded bend or **Sea** for the lighthouse. Switching views keeps the city, fish probabilities and current cast intact.

Changes appear on all displays as you make them. **Save** keeps them. **Cancel** or closing the panel discards the preview. Choose **Reset to live** and save to reset time, weather and season. **Reset scene overrides** on the tray menu saves that reset immediately. Both keep your chosen waterscape.

Locking Windows pauses rendering. LakeView checks the desktop and displays again after unlock or wake. When Explorer restarts, LakeView waits for the desktop to return and restores the wallpaper. Fishing follows real elapsed time, including the ten-minute window to reel in.

**Pause covered displays** is on by default. LakeView pauses each display independently when a fullscreen window covers it or a maximized window fills the work area. Moving the window away resumes animation. Windows Terminal and classic console windows keep the background running even when maximized or out of focus. Fishing, alerts and weather updates continue. If another transparent app triggers a pause, turn this option off in the tray. LakeView remembers your choice.

The tray shows the Sun and Moon’s direction and altitude, plus lunar illumination. The sky uses the selected city and date. A clear night is best for seeing the Milky Way, stars and occasional meteors. The landscape and projection are artistic interpretations. Open **Graphics & performance** in the tray. Changes apply immediately and persist across restarts.

- **Quality** defaults to High. High, Balanced and Economy render the distant scene and reflections at 100%, 75% and 50% of screen width and height. OpenGL keeps the water surface, near shore and fishing gear at native resolution. Software mode scales the static background.
- **Frame limit** defaults to Automatic. Wildlife raises the frame rate only on the display where it appears. Rain, snow and bites raise it on all active displays. You can choose 8, 15, 24, 30 or 60 FPS instead. Actual frame rates depend on workload and hardware. Choose 8 FPS for the previous power saver limit.
- **Save power on battery** is on by default. It temporarily selects Economy at up to 8 FPS until AC power returns. Displays with Windows Terminal or a classic console keep your chosen settings even when automatic pausing is off.

If OpenGL is unavailable, the software renderer simplifies lighting and reflections.

## Wildlife and fishing

Double-click the tray icon with the left mouse button to open the fishing dock. With **Fishing mode** off, double-clicking opens nothing. If the first click lands a fish, the basket stays open.

With **Wildlife** enabled, fish sometimes leap from the lake in dry weather. You can see them even with **Fishing mode** off. These jumps use no bait and do not signal a bite.

When a fish bites, the rod bends and the float dips and moves sideways. You have **10 minutes** from the bite to reel in. Click the tray icon or the countdown card to reel in. Closing the card leaves the fish on the line until the deadline. The timer keeps running during sleep and full-screen activities.

Enable **Bite alerts** and choose **Test bite alert** for a 12-second preview. When a fish bites, the tray icon turns orange and LakeView displays a countdown card in the upper-right corner of your desktop. If you leave full-screen or presentation mode before the deadline, the card reappears.

## Fishing, catches and the shop

Open **Fishing…** from the tray. You start with 80 coins and unlimited dough. All monitors share a single line and a single save. Leave the dock open or close it while you wait. You can also press **Space** in the fishing panel or choose **Reel in** from the tray when a fish bites.

- **Dock** — The clock shows elapsed time. A cast takes 10 minutes to 10 hours, usually averaging one to two hours. Switching to a different bait immediately recasts the line and restarts the timer. Changing the city or scene keeps the current timer. Changing the sky clock does not change real elapsed time.
- **Catch animation** — Enabled by default. Your catch is recorded before the full-screen animation plays on the display you used. Click or press Esc, Space or Enter to skip. Toggle the animation at the dock or in the tray. **Preview catch animation** shows ordinary species without changing your save.
- **Wishing stars** — In clear night skies, keep time and weather live with at least one display rendering. Three golden wishing stars in one cast guarantee a mythic bite, no earlier than ten minutes after casting. Reel in within ten minutes as usual. Ordinary meteors do not count. All displays share the same count. It survives restarts, pauses while locked, closed or fully paused, and resets with each new cast.
- **Fish guide** — Select a silhouette to see preferred waters, seasons, times, weather and bait. Landing a fish reveals its picture. There are 30 ordinary species and three rare hidden species plus one mythic species that only appear after you land them. Lake populations are simulated.
- **Basket** — Select **Sell** and then **Confirm sale** to earn coins. Your collection and personal records stay intact.
- **Shop** — Each bait pack contains five portions. Select bait at the dock. Each cast uses one portion of paid bait. A bite costs nothing extra. Switching bait forfeits the old portion. Selecting the same bait again does nothing. The last portion stays on the hook even when you have none left in stock. After a catch, the line is automatically recast with the same bait. If you have none left or a fish escapes, the next cast uses free dough. Matching paid bait multiplies a species’ selection weight by 4.4. The carbon rod increases the selection weight of large fish by 60%, the quiet reel reduces the average wait from the next cast and the float doubles the weight of the three rare species in ordinary rolls. Gear upgrades stack and are permanent. Coins have no cash value.

Turning off **Fishing mode** hides gear, panels and alerts. It pauses a waiting cast. A fish already on the line still has its original deadline. After sleep or exit, real time still counts and at most one missed bite is processed on return.

## Files and support

Settings and saves are in `%LOCALAPPDATA%\LakeView`. The files `language.txt`, `scene.json`, `weather-location.json` and `fishing.json` are independent. The previous fishing save is kept as `fishing.json.bak`. Forecast data lives in `forecast-v2`. The switches `--settings`, `--customize` and `--fish` open the corresponding panel at startup. To force software rendering, set `LAKEVIEW_SOFTWARE=1` before launching.

Astronomy Engine and the HYG star catalogue are covered by the included LICENSE.txt and HYG-NOTICE.txt. See the data notices below for weather and city sources.

[Terms](https://docs.api.met.no/doc/TermsOfService) · [Privacy](https://www.met.no/en/About-us/privacy) · MET Norway and GeoNames data adapted under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). See WEATHER-NOTICE.txt and UNICODE-LICENSE.txt.
