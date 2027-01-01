# Meanwhile in Yonder

There is a small pixel village on your Windows desktop, behind the icons. A person in a red hat lives there with a small white dog.

![A small village in the snow at night. The dog leaves its house and runs to the person in the red hat](docs/village.gif)

While you work, the two of them are busy with their own day. When you finish your work and go back to your desktop, they are still there.

You can bother them a little. They do not mind very much.

![The person in the red hat is thrown into the snow and the dog runs after them](docs/throw.gif)

There is nothing you have to do. You can leave the app running and look at the village whenever you feel like it.

## Places

The two of them also like to travel, and you can go with them. You can watch the northern lights in Akureyri, the cherry blossoms in Kyoto and the sunset in Santorini.

![Twelve places: Seoul, Kyoto, Hong Kong, Cappadocia, Santorini, Venice, Paris, London, Kinderdijk, Zermatt, Akureyri, New York](docs/places.png)

There are twelve places to visit. Three places are open from the start, and one more place opens every second day you use the app. Until a place opens, its name on the signpost is covered with snow.

## Bedtime

The village has a bedtime, and you choose the time. When it comes, everyone goes home and the lights go out. Maybe it is time for you, too.

![Everybody walks home, the lights go out and the dog falls asleep in its house](docs/night.gif)

## Good to know

- **The signpost is the menu.** Click it to choose a place, a mood, the sounds and the settings.
- **You can listen to the village.** The fire, the wind, the rain and the guitar can each be turned on or off.
- **Your wallpaper stays the same.** You see it again when you quit the app.

<img src="docs/menu.png" width="360" alt="The wooden menu that opens from the signpost">

## Running the app

The app runs on Windows 10 and Windows 11. You can get it for free from the [Microsoft Store](https://apps.microsoft.com/detail/9nqqkk4srbtc).

You can also build the app yourself. You do not have to install anything, because Windows already includes the compiler.

1. Download this repository.
2. Double-click `build.bat`.
3. Double-click `Meanwhile.exe`.

## Privacy

The app has no network code, and it does not read what you type. While it is running, it looks at these things:

- **The mouse.** The app needs to know when you touch the village.
- **The program you are using.** If the program is a browser, the app also reads the window title. The app uses this to guess whether you are working or resting. It compares the name and the title with the lists in [`activity.json`](data/common/activity.json) and never saves them.
- **How long you have been away.** The app checks how long the mouse and the keyboard have not been used.

The app saves the village, your settings, a short log and your birthday, if you set one, in `%LOCALAPPDATA%\Meanwhile`. Nothing leaves your computer. You can read more in [PRIVACY.md](PRIVACY.md).

## How it works

The app is written in C# with WinForms on .NET Framework 4.8. It uses no other libraries.

```
src/Core   the people, the animals, the snow and the drawing (no Windows code)
src/Win    the desktop window, the mouse, the sound and the menu
data       the places, the people, their actions and the pictures
tests      automatic checks that run the village without a desktop
```

The villagers do not follow a script. Each villager chooses what to do next. The choice depends on who they are, what is nearby, the time of day and the mood you picked.

To add a place, add a folder to `data/places` with a `place.json` file and 480x320 background pictures. The new place then appears in the menu. You can reuse the benches, fires and lamps in `data/common`.

Run `test.bat` to start the checks. Run `test.bat month` to simulate thirty days as well.
