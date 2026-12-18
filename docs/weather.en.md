# Four Seasons Fishing user guide

## Start and choose a language

New users see **Getting started** on the first normal launch. Reopen it from **More settings → Getting started** in the system tray. Closing the guide keeps the wallpaper running.

Run `FourSeasonsFishing.exe` on 64-bit Windows with .NET Framework 4.8. Press **Win + D** to see the lake. Open the tray menu by right-clicking the teal mountain icon. **Exit Four Seasons Fishing** restores the desktop.

**Fishing without wallpaper** — Clear **More settings → Live wallpaper** to restore the previous desktop on all monitors. This choice persists. Fishing, bite alerts and weather updates continue according to your settings. Wishing stars pause until the wallpaper is visible again.

**Share a catch** — Click **Share catch** or press **S** during the catch animation. You can also share the latest catch from the dock or any stored catch from **Catches**. Copy the image with **Ctrl+C** or save a PNG with **Ctrl+S**. Cards include the fish, weight, water and local date. Generation is offline and omits your city and coordinates. Nothing is posted automatically.

If live wallpaper is enabled and you still see the Windows background, click **Wallpaper unavailable · Retry** or choose **More settings → Reapply wallpaper**. Running Four Seasons Fishing again checks the desktop and opens **Environment settings**. To update, exit the old version from the tray before starting the new one.

Choose **More settings → Language** (更多设置 → 语言 / 更多設定 → 語言) and select **English**, **简体中文**, **繁體中文** or **System default**. Four Seasons Fishing uses English for other system languages. A change takes effect immediately and is remembered. It keeps your city, forecast choice, scene preview and fishing progress. Old catches retain the original spelling of the location.

## Weather and location

Right-click the Four Seasons Fishing tray icon and choose **Environment settings**, then open the **Location & weather** tab. Search for a town by its local name or an alias. Select a result, then save. For nearby results, choose **Use Windows location**. This one-time lookup is optional. If Windows denies access, choose **Open location settings** to enable Location services and desktop app access, then return and try again. You can also choose **Search manually**. The desktop app does not save or transmit your device coordinates.

**Offline by default.** Four Seasons Fishing uses an adapted GeoNames index and Windows time zone rules. Local simulation varies by time, season and latitude. It also works when you leave the city blank.

**Online forecasts.** Check the forecast box and save to connect directly to MET Norway. The service logs your IP and the selected city centre coordinates rounded to two decimals in Norway. Uncheck and save to stop future requests. Clearing your city does not erase existing local forecast caches or catch history.

Four Seasons Fishing interpolates wind, clouds and temperature between hourly forecasts. It uses cached forecasts when available and falls back to a simulated sky offline. Conditions may differ from actual observations. Forecast requests for the same location are spaced at least three hours apart and respect the provider’s cache lifetime. A fixed weather override pauses requests.

## Customize the view

Choose **Environment settings** and open the **Scene** tab. Time, weather and season can follow real conditions independently.

- **Time** — Leave **Live time** checked for the local time in your city. Drag the slider or enter a 24-hour time to hold the sky at that minute of the current day. Clouds, waves and wildlife keep moving.
- **Weather** — Select clear, cloudy, overcast, fog, rain, thunderstorm or snow. **Auto** uses the current forecast or offline simulation. Lightning is animated without sound.
- **Season** — Change the local foliage, snow cover and fishing conditions. Seasons leave the astronomical date unchanged.
- **Waterscape** — Waters are chosen in **Dock → Maps**, not in this panel. Start at the Lake. The Stream requires 10 catches and 6 species. The Wide river requires 25 catches, 12 species and 8 catches in the Stream. The Sea requires 50 catches, 20 species and 12 catches each in the Stream and Wide river. Local catches count toward the total. When only the species target remains, eligible undiscovered ordinary fish get twice their usual weight relative to collected ordinary fish. Rare and mythic odds stay the same. Duplicates increase catch counts only. Escapes earn no progress. Selling keeps your progress. Older saves retain catches, species and unlocked waters. A locked location opens at the Lake.
- **Switching waters** — Check progress in **Dock → Maps** and choose **Fish here** to switch immediately. Switching keeps your bait, timer and wishing stars. A bite returns you to the saved location. Reel in or wait for the fish to escape before switching.

Changes appear on all displays as you make them. **Save** keeps them. **Cancel** or closing the panel discards the preview. Choose **Reset to live** and save to reset time, weather and season. **More settings → Reset scene overrides** on the tray menu saves that reset immediately. Both keep the current water.

Locking Windows pauses rendering. Four Seasons Fishing checks the desktop and displays again after unlock or wake. When Explorer restarts, Four Seasons Fishing waits for the desktop to return and restores the wallpaper. Fishing follows real elapsed time, including the ten-minute window to reel in.

**Pause covered displays** is on by default. Four Seasons Fishing pauses each display independently when a fullscreen window covers it or a maximized window fills the work area. Moving the window away resumes animation. Windows Terminal and classic console windows keep the background running even when maximized or out of focus. Fishing, alerts and weather updates continue. If another transparent app triggers a pause, turn this option off under **More settings → Graphics & performance**. Four Seasons Fishing remembers your choice.

**More settings → Weather, Sun & Moon** shows the Sun and Moon’s direction and altitude, plus lunar illumination. The sky uses the selected city and date. A clear night is best for seeing the Milky Way, stars and occasional meteors. The landscape and projection are artistic interpretations. Open **More settings → Graphics & performance** in the tray. Changes apply immediately and persist across restarts.

- **Quality** defaults to High. High, Balanced and Economy render the distant scene and reflections at 100%, 75% and 50% of screen width and height. OpenGL keeps the water surface, near shore and fishing gear at native resolution. Software mode scales the static background.
- **Frame limit** defaults to Automatic. GPU rendering targets about 24 FPS even on calm water. Software rendering still speeds up for wildlife, rain, snow and bites. You can choose 8, 15, 24, 30 or 60 FPS instead. Actual frame rates depend on workload and hardware. Choose 8 FPS for the previous power saver limit.
- **Save power on battery** is on by default. It temporarily selects Economy at up to 8 FPS until AC power returns. Displays with Windows Terminal or a classic console keep your chosen settings even when automatic pausing is off.

If OpenGL is unavailable, the software renderer simplifies lighting and reflections.

## Wildlife and fishing

Double-click the tray icon with the left mouse button to open the fishing dock. Turn off **Fishing mode** under **Fishing options** to hide the fishing menus and disable double-click. Choose **More settings → Enable fishing** to bring them back. If the first click lands a fish, **Catches** stays open.

With **More settings → Wildlife** enabled, fish sometimes leap from the lake in dry weather. You can see them even with **Fishing mode** off. These jumps use no bait and do not signal a bite.

When a fish bites, the rod bends and the float dips and moves sideways. You have **10 minutes** from the bite to reel in. Click the tray icon or the countdown card to reel in. Closing the card leaves the fish on the line until the deadline. The timer keeps running during sleep and full-screen activities.

Under **Fishing options**, enable **Bite alerts** and choose **Test bite alert** for a 12-second preview. When a fish bites, the tray icon turns orange and Four Seasons Fishing displays a countdown card in the upper-right corner of your desktop. If you leave full-screen or presentation mode before the deadline, the card reappears.

## Fishing, catches and the shop

Open **Fishing…** from the tray. You start with 80 coins and unlimited dough. All monitors share a single line and a single save. Leave the dock open or close it while you wait. You can also press **Space** in the fishing panel or choose **Reel in** next to the countdown at the top of the tray menu when a fish bites.

- **Auto-reel (50%)** — Off by default. Enable it at the dock or under **Fishing options**. Each bite gets one immediate attempt with a 50% chance of success, including mythic fish. Turning it on during a live bite also triggers an attempt. Expired bites stay expired. A catch counts toward your collection. A miss lets the fish escape and switches the next cast to free dough. Check the fishing log for results. Automatic attempts skip alerts, the full-screen animation and the catch window. Auto-cast independently controls whether you cast again.
- **Casting** — Auto-cast is on by default. Switch it off at the dock or in **Fishing options** to finish your current cast and wait after a catch or escape. In manual mode, confirming **Bring line in** or changing bait ends the cast and clears its wishing stars. Used bait is not refunded. Select bait and press **Space** at the dock or choose **Cast** at the dock or in the tray. While ready to cast, the timer stays off and bait remains in stock, even after restarting. Turning Auto-cast back on with the line in casts immediately. **Cast animation** is on by default. Turn it off at the dock or in **Fishing options** to skip the motion for both manual and automatic casts. Bait, timing and the catch animation stay unchanged. Fishing still works with the wallpaper off.
- **Dock** — The clock shows elapsed time. The banner reflects your current fishing spot, time, season and weather, in sync with the wallpaper. When the wallpaper is off or paused on all displays, the dock animates ripples and precipitation independently. Previewing another water keeps the banner on your saved spot. A cast takes 10 minutes to 10 hours, usually averaging one to two hours. With Auto-cast on, switching to a different bait immediately recasts the line and restarts the timer. Changing the city or scene keeps the current timer. Changing the sky clock does not change real elapsed time.
- **Catch animation** — Enabled by default. Your catch is recorded before the full-screen animation plays on the display you used. Click or press Esc, Space or Enter to skip. Toggle the animation at the dock or under **Fishing options**. **Preview catch animation** shows ordinary species without changing your save.
- **Wishing stars** — In clear night skies, keep time and weather live with at least one display rendering. Three golden wishing stars in one cast guarantee a mythic bite, no earlier than ten minutes after casting. Reel in within ten minutes as usual. Ordinary meteors do not count. All displays share the same count. It survives restarts, pauses while locked, closed or fully paused, and resets with each new cast.
- **Fish guide** — The guide opens on your current water. Select any unlocked water or **All unlocked**, then filter by **All**, **Found** or **Missing**. The progress bar counts each visible species once across the selected waters. Browsing keeps your fishing spot unchanged. Use the mouse wheel, left and right arrows or Page Up and Page Down in the guide and **Catches**. Select a silhouette for clues. There are 42 ordinary species, 4 hidden rare species and 2 mythic species. Rare and mythic species appear only after you land them. The Stream and Wide river each have 3 exclusive species. The Sea has 8 exclusive species. Marine and freshwater catches are separate, including the reward for three wishing stars.
- **Catches** — Choose **Sell** for one fish, **Multi-select** to pick catches across pages, or **Sell all** for every page. Review the count and total before confirming. Rare and mythic fish are flagged. Fish caught during review stay in your inventory. Your collection and personal records stay intact.
- **Shop** — Each bait pack contains five portions. Select bait at the dock. Each cast uses one portion of paid bait. A bite costs nothing extra. Switching bait forfeits the old portion. Selecting the same bait again does nothing. The last portion stays on the hook even when you have none left in stock. Auto-cast uses the same bait after a catch. If you have none left or a fish escapes, the next cast uses free dough. Each of the five specialist baits multiplies the draw weight of matching species by 4.4. Earthworms cost 10 coins for five and work in all waters. They shorten the wait beyond the first 10 minutes by 5%, turning a 90-minute wait into 86 minutes. They give no bonus to specific or rare fish. Under **Shop → Gear upgrades**, choose a category or press the left and right arrow keys. Each of five slots has three models. Purchases replace the active item in that slot. You can remove and re-equip purchases for free without recasting, using bait or losing stored catches. Coins have no cash value.
- **Shore setup** — The padded seat box stays on the bank. The lake, wide river and stream use a fixed-line pole with a slender float and a rig winder beside the bait. At sea the same purchases switch to a guided rod, spinning reel and sea float. Equipment bonuses carry over. Equipping a seat box changes the box on the bank. Removing it restores the local default.
- **Rods and floats** — Carbon gives large species (maximum mass at least 4 kg) 60% more draw weight. Brook gives smaller species 80% more. Ember gives species that prefer your bait 50% more. The finder doubles rare draw weight, Scout boosts missing common species by 80% and Season boosts in-season fish by 70%. These bonuses affect ordinary draws within the current water. Any float style fits any sensor.
- **Winders and reels** — Quiet works all day. Twilight gives a stronger boost at dawn and dusk, and Moon at night. The wait and wishing star timing are fixed when you cast.
- **Rests and boxes** — Bamboo adds 5% mass all day, Rock adds 15% in rain, storms or snow, and Glow adds 12% at night. Species limits still apply. The Trail box adds 8% to all prices, the Glacier cooler adds 15% for fish weighing at least 2 kg and the Sprint box adds 20% for fish under 1 kg. Mass and the resulting sale bonus are fixed at the bite. Prices in **Catches** include the bonus.
- **Shop → Float styles** — Vermilion is free. Amber, Sea glass and Cherry bloom cost 600, 1,500 and 3,000 coins. Select the price and confirm to buy. Each style has both a freshwater and a marine version. Switching owned styles is free. **Remove** restores Vermilion. Styles work with or without the sensor and have no effect on bait, wishes or bite times.
- **Keyboard** — Ctrl + Tab cycles through the four fishing tabs. Add Shift to go back. Tab selects a control and Enter activates it. Esc cancels a pending sale or color purchase before closing the window. Scroll down to reach Save on small displays.

Turning off **Fishing mode** hides gear, panels and alerts. It pauses a waiting cast. A fish already on the line still has its original deadline. After sleep or exit, real time still counts and at most one missed bite is processed on return.

## Files and support

Settings and saves are in `%LOCALAPPDATA%\LakeView`. The files `language.txt`, `scene.json`, `weather-location.json` and `fishing.json` are independent. A backup is created on the first save. If the main save is missing or damaged, Four Seasons Fishing checks `fishing.json.bak` and then `fishing.json.next`. Recovery keeps the damaged original. If all copies are invalid, writing stops. Forecast data lives in `forecast-v2`. The switches `--settings`, `--customize` and `--fish` open the corresponding panel at startup. To force software rendering, set `LAKEVIEW_SOFTWARE=1` before launching.

Astronomy Engine and the HYG star catalogue are covered by the included LICENSE.txt and HYG-NOTICE.txt. See the data notices below for weather and city sources.

[Terms](https://docs.api.met.no/doc/TermsOfService) · [Privacy](https://www.met.no/en/About-us/privacy) · MET Norway and GeoNames data adapted under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). See WEATHER-NOTICE.txt and UNICODE-LICENSE.txt.
