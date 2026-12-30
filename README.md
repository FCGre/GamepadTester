# PlayStation & Xbox Gamepad Tester

A fast, lightweight, offline desktop tool for testing and diagnosing **DualSense (PS5)**, **DualSense Edge**, **DualShock 4**, **Xbox / XInput**, **Nintendo Switch Pro**, and third-party HID/DirectInput controllers — featuring a modern **WinUI 3 Fluent 2** interface (Cobalt default) and optional **offline WebGL 3D models**.

## Features

- **Wide Controller Support**
  - Direct Sony HID protocol over **USB and Bluetooth** for **DualShock 4**, **DualSense**, and **DualSense Edge** (automatic full-report activation with CRC-32).
  - Full support for **Xbox / XInput**, **Nintendo Switch Pro**, and generic HID / WinMM controllers with automatic range calibration.
- **2D Schematic & Interactive Offline 3D Viewer**
  - Opens immediately in a crisp **2D** view (default) for instant launch and low resource usage.
  - One-click **3D** mode powered by offline **Three.js + WebView2** hosting detailed **DualSense** and **Xbox Elite** models with procedural studio reflections (PMREM) and live **gyroscope rotation** on DualSense / DualShock 4.
  - Automatic graceful fallback to 2D whenever WebView2 Runtime is unavailable or resets.
- **Analog Stick & Trigger Diagnostics**
  - Real-time `X / Y`, raw byte values, deadzone adjustment, **Circularity Test** (Avg Circularity Error %), reference baseline comparison, and **EMA micro-drift vs. jitter** separation.
- **Touchpad, IMU & Polling Metrics**
  - Live 2-finger touchpad tracking, 6-axis gyroscope & accelerometer horizon with **Zero IMU** tare, button chatter detection, and polling rate analysis with **Jitter / StdDev** and latency histogram.
- **Hardware Lab**
  - Left/right **rumble** motor testing, **RGB lightbar** & **Player LED** control, **DualSense adaptive triggers** (`Feedback`, `Weapon`, `Vibration`), and controller **speaker / mic / jack** audio test.
- **Reporting & Themes**
  - Exportable **HTML+SVG**, **TXT**, and **shop receipt** reports, full **PNG** screenshots (including the live 3D frame), **5 WinUI 3 Fluent 2 themes** (Cobalt default), and instant **English / Persian** switching.

## Run

Run `GamepadTester.exe` directly from the release archive (`GamepadTesterOffline-v2.5.0-x86.zip`).

- Requires Windows with .NET Framework 4.5 or newer (WebView2 Runtime is optional for the 3D viewer).

## Build

```bat
build.bat
```

To build, run all 72 automated tests, and package the release archive:

```bat
release.bat
```

## Credits

- **Design & Development:** `<FCGRE/>`
- **DualSense 3D Model:** Chizuko V (CC BY 4.0)
- **Xbox Elite 3D Model:** Rusfort (CC BY 4.0)
- **3D Reference & Assets:** KevzPeter / Online-Controller-Tester
- **Rendering Engine:** Three.js (MIT) & Microsoft WebView2

---

<div dir="rtl">

# تستر دسته PlayStation و Xbox

یک ابزار سریع، سبک و کاملاً آفلاین برای تست و عیب‌یابی تخصصی دسته‌های **DualSense (PS5)**، **DualSense Edge**، **DualShock 4**، **Xbox / XInput**، **Nintendo Switch Pro** و کنترلرهای متفرقه (HID / DirectInput) با رابط کاربری **WinUI 3 Fluent 2** (تم پیش‌فرض کبالت) و **نمایشگر سه‌بعدی آفلاین WebGL**.

## ویژگی‌ها

- **پشتیبانی گسترده از کنترلرها**
  - ارتباط مستقیم HID سونی روی **USB و بلوتوث** برای **DualShock 4**، **DualSense** و **DualSense Edge** (فعال‌سازی خودکار گزارش کامل با CRC-32).
  - پشتیبانی از **Xbox / XInput**، **Nintendo Switch Pro** و کنترلرهای عمومی HID / WinMM با کالیبراسیون خودکار محدوده محورها.
- **نمای ۲ بعدی و مدل سه‌بعدی تعاملی آفلاین**
  - اجرا در حالت پیش‌فرض **۲ بعدی** برای باز شدن سریع و مصرف پایین منابع.
  - جابه‌جایی آنی به حالت **۳ بعدی** آفلاین (Three.js + WebView2) با مدل‌های دقیق **DualSense** و **Xbox Elite**، بازتاب نور استودیویی (PMREM) و **چرخش زنده ژیروسکوپ** روی DualSense و DualShock 4.
  - بازگشت خودکار به نمای ۲ بعدی در صورت نبود یا خطای WebView2 Runtime.
- **تحلیل دقیق آنالوگ و تریگرها**
  - نمایش لحظه‌ای `X / Y`، مقادیر خام، تنظیم Deadzone، **تست دایره‌ای (Circularity Test)** با درصد خطا، ذخیره الگوی مرجع و تفکیک **دریفت ثابت (EMA)** از نویز لحظه‌ای (Jitter).
- **تاچ‌پد، سنسور حرکتی و پایداری Polling Rate**
  - ردیابی زنده تاچ‌پد ۲ انگشتی، افق ژیروسکوپ/شتاب‌سنج با دکمه **Zero IMU**، تشخیص پرش دکمه (Chatter) و نمایش نرخ نمونه‌برداری همراه با **Jitter / StdDev** و هیستوگرام تأخیر.
- **آزمایشگاه سخت‌افزار**
  - تست موتورهای **ویبره** چپ و راست، کنترل **لایت‌بار RGB** و چراغ‌های بازیکن، **تریگرهای تطبیقی DualSense** و تست **اسپیکر، میکروفون و جک صدا**.
- **گزارش‌گیری و ظاهر**
  - خروجی گزارش **HTML+SVG**، **TXT** و **رسید فروشگاهی**، ذخیره اسکرین‌شات **PNG** (شامل تصویر سه‌بعدی)، **۵ تم WinUI 3 Fluent 2** (پیش‌فرض Cobalt) و تغییر زبان آنی **فارسی / انگلیسی**.

## اجرا

فایل `GamepadTester.exe` را پس از استخراج آرشیو انتشار (`GamepadTesterOffline-v2.5.0-x86.zip`) مستقیماً اجرا کنید.

- پیش‌نیاز: ویندوز دارای .NET Framework 4.5 یا جدیدتر (برای نمای ۳ بعدی، WebView2 Runtime مورد نیاز است).

## ساخت مجدد

```bat
build.bat
```

برای ساخت، اجرای ۷۲ تست خودکار و تولید بسته انتشار:

```bat
release.bat
```

## عوامل و منابع

- **طراحی و توسعه:** `<FCGRE/>`
- **مدل سه‌بعدی DualSense:** Chizuko V (CC BY 4.0)
- **مدل سه‌بعدی Xbox Elite:** Rusfort (CC BY 4.0)
- **منبع و مرجع سه‌بعدی:** KevzPeter / Online-Controller-Tester
- **موتور رندر گرافیکی:** Three.js (MIT) و Microsoft WebView2

</div>
