# DualShock & DualSense Offline Tester (Windows 8 32-bit / x86)

یک ابزار کاملاً آفلاین، سبک و پرتابل برای تست تخصصی دسته‌های **PlayStation DualShock 4**، **DualSense (PS5)**، **DualSense Edge** و سایر گیم‌پدهای استاندارد (XInput / DirectInput)، الهام‌گرفته از سایت‌های مطرح تست گیم‌پد مثل **hardwaretester.com/gamepad** و **dualshock-tools.github.io**.

## ویژگی‌ها (Features)
- **اجرای بومی روی ویندوز ۸ ۳۲ بیتی (Win32 x86 / .NET Framework 4.5)** بدون نیاز به اینترنت، مرورگر کروم یا نصب فایل اضافه (تک‌فایل پرتابل `GamepadTester.exe`).
- **پشتیبانی مستقیم از پروتکل HID سونی (USB و Bluetooth):**
  - تشخیص خودکار **DualShock 4 (v1 / v2 / Dongle)** و **DualSense / DualSense Edge**
  - فعال‌سازی خودکار گزارش کامل بلوتوث (`0x11` برای DS4 و `0x31` برای DualSense) با محاسبه **CRC-32**
- **تست آنالوگ و تست دایره‌ای (Circularity Test):**
  - نمایش لحظه‌ای مختصات `X / Y`، مقادیر خام (`Raw`)، ددزون و دریفت
  - محاسبه **درصد خطای دایره‌ای (Avg Circularity Error %)** مشابه `hardwaretester.com`
- **نمایش زنده تاچ‌پد ۲ انگشتی و سنسور ۶ محوره (Gyroscope & Accelerometer)**
- **تست سخت‌افزاری دسته:**
  - تست **ویبره (Rumble)** موتور چپ و راست (اسلایدر + تست پالس ۱ ثانیه‌ای)
  - تغییر رنگ **لایت‌بار (RGB Lightbar)** و **چراغ‌های بازیکن (Player LEDs)**
  - تست **تریگرهای تطبیقی DualSense (Adaptive Triggers)** در حالت‌های `Feedback`، `Weapon` و `Vibration`
- **نمایش وضعیت باتری، نوع اتصال (USB/BT)، نرخ نمونه‌برداری (Polling Rate Hz) و تغییر زبان فارسی / انگلیسی (`FA / EN`)**

## اجرا (Run)
فایل `dist\GamepadTester.exe` را مستقیماً اجرا کنید.

## ساخت مجدد (Build)
```bat
build.bat
```
پیش‌نیاز ساخت: کامپایلر داخلی ویندوز `csc.exe` در مسیر `C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe`.
