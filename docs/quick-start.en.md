# Akış for Windows

Akış is a Turkish-language download manager for Windows 10 or later (x64). It queues downloads from Chrome or Opera, supports per-file speed limits and can save publicly accessible videos.

1. Download **Akis-Setup.exe** from the [2.7.0 release](https://github.com/Cruesoul/Akis/releases/tag/v2.7.0) and run it.
2. Open Akış and click **Tarayıcı eklentisi** to find the extension folder.
3. In Chrome open **chrome://extensions**. In Opera open **opera://extensions**. Enable Developer mode, choose **Load unpacked**, and select that folder.
4. Open the extension. **Masaüstü bağlı** confirms that it can reach the desktop app. To save a video, play it on its own page and click **Kuyruğa ekle**. For a direct file URL, use **Bağlantı ekle** in the desktop window.

Closing the window keeps downloads running. To exit, right-click the tray icon and choose **Çıkış**. After upgrading, reload the extension and refresh any open video tabs.

Resume support depends on the server. HLS restarts when resumed. Some videos require a browser session or use DRM. See the [release notes and known issues](surumler.md) or [report a problem](https://github.com/Cruesoul/Akis/issues/new/choose).

Version 2.7 adds up to three simultaneous desktop downloads, optional verified ranges for large direct files, clipboard suggestions and an in-app yt-dlp updater. For authenticated files, enable the site's session option and keep its HTTPS tab open. The browser sends file bytes to Akış using your existing same-origin session.
