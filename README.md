# 曲间云库 · SoundSpace-Vault

Android 和 Windows 云端音乐库管理器，支持歌手/专辑分类、元数据识别、原质量上传，以及歌词与封面管理。

## 下载与安装

从本仓库的 [Releases](../../releases) 下载 APK 或 Windows EXE。这是面向旧设备的测试构建，并非应用商店正式发布；实际兼容性可能因系统版本而异。

Android 8.0+；Windows 版 1.0.3 支持 .NET Framework/WPF，使用自己的 Koofr WebDAV 账户。

## 隐私与安全

发布内容不含个人云盘账号、密码、签名私钥、个人书籍或音乐。联网功能仅在你提供账户后使用你的云库。请仅访问有权访问的内容。

## 编译 Android 版

使用 Android Studio，JDK 17、Android SDK 35 和 Gradle 8.9，打开根目录后执行 `gradle :app:assembleDebug`。首次构建需下载依赖；不附私人签名密钥，自行构建的签名可能与 Releases 不同。

Windows 源码位于 `windows/`；使用 .NET Framework 4.x C# 编译器及 WPF、System.Net.Http、System.Xml.Linq、System.Security、Windows Forms、System.Drawing 组件。

## 许可证

本项目公开供用户体验和查看源码；暂未指定额外的代码再分发许可证。第三方依赖遵循各自授权。

