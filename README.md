# 曲间云库

> **手机版已合并**：自 [曲间 1.0.12](https://github.com/entern1t1/SoundSpace/releases/tag/v1.0.12) 起，Android 云库管理功能已合并到曲间播放器，使用同一 WebDAV 登录即可直接下载、导出、分类上传与管理云端音乐。新用户请安装曲间，不必单独安装手机版云库。
>
> 本仓库保留 Windows 独立客户端及 Android 历史源码与安装包。Windows 版本继续独立使用，不受合并影响。

曲间云库是为 Sony Xperia XZ1 等老款 Android 手机和小屏设备上的曲间播放器配套制作的音乐管理工具。Windows 客户端用于在电脑整理收藏、将本地音频上传到 WebDAV，再由曲间或其他支持 WebDAV 的播放器读取同一目录；原 Android 客户端以 XZ1 为重点适配目标，其功能现已合并至曲间。

- [Android 1.0.2（历史版本，不再单独维护）](https://github.com/entern1t1/SoundSpace-Vault/releases/tag/v1.0.2-android)
- [Windows 1.0.6](https://github.com/entern1t1/SoundSpace-Vault/releases/tag/v1.0.6-windows)
- Android 8.0+ / Windows x64（.NET Framework 4.x 和 WPF）

## 记住 WebDAV 登录

新版在本机加密保存凭据，Android 使用 Keystore，Windows 使用 DPAPI。相同地址和账号时密码留空继续使用；变更地址或账号须重新输入。断网或验证失败保留上一份已确认的连接，初次离线提交的配置作为待验证记录保留，不会显示已连接。仅手动清除登录会删除凭据，原曲库不动。

<img src="docs/v102-credential-saved.png" width="280" alt="Android 登录已保存（模拟测试）" />

## 界面

以下为发布版实际运行截图。Android 使用测试环境；Windows 导入队列使用示例曲目，未填入实际账户信息。

| Android 导入队列 | Android 连接设置 |
| --- | --- |
| <img src="docs/queue.png" width="280" alt="Android 导入队列" /> | <img src="docs/settings.png" width="280" alt="Android 连接设置" /> |

| 全库下载确认 | 下载结果 |
| --- | --- |
| <img src="docs/v101-bulk-summary.png" width="280" alt="选择全部歌曲" /> | <img src="docs/v101-bulk-result.png" width="280" alt="下载结果" /> |

Android 批量下载截图使用模拟 WebDAV 与静音 WAV 测试文件，不含真实曲库数据。
### Windows 1.0.6 新图标与关于

<img src="docs/v106-windows-icon.png" width="96" alt="新版图标" />

关于页展示开发者 GitHub 头像、版本、项目和更新入口、许可说明。点击链接使用默认浏览器，不会在后台联网。

![关于（示例环境）](docs/v106-windows-about.png)

**Windows 导入队列**

![Windows 导入队列](docs/windows-queue.png)

## 功能

**Android（历史版本）**

- 连接自己的 HTTPS WebDAV 音乐目录，浏览、下载原文件和删除单个云端文件。
- 一键下载整个音乐根目录，按原文件名前缀编号全局排序（无编号排尾），保留原分类与文件名，并下载同目录对应的歌词、译文和封面。系统目录授权后串行流式保存；已有同名文件不覆盖，支持进度、取消和失败重试。
- 从手机选择多首音乐，读取音频标签，按专辑歌手/专辑生成归档建议。
- 上传前编辑曲目分类和文件名，预览队列、移除项目；自动创建缺失目录，不覆盖同名文件。
- 支持常见 MP3、FLAC、M4A、WAV、OGG、OPUS 等音频文件，原音频不转码。

**Windows**

- 导入单曲或整个本地文件夹，按标签或「歌名 - 歌手」文件名整理。
- 匹配同名原文歌词、翻译歌词及封面；可以手动关联与补传附件。
- FLAC 支持复制式元数据嵌入，不修改原始音频数据；原文件保留。
- 预览分类，批量上传待处理曲目；原始音频上传时不转码，也不覆盖已有同名文件。
- 云端浏览、下载和删除；连接信息使用 Windows DPAPI 加密保存。

## 用法

1. 准备自己的 WebDAV 音乐目录，例如 `https://app.koofr.net/dav/Koofr/Music/`，在服务商页面生成应用专用密码。
2. Android 打开「连接云端」；Windows 打开「连接设置」，输入音乐目录和账号。
3. 在导入队列选择歌曲或文件夹，检查歌手与专辑。标签缺失或识别有误时，先修改建议再上传。
4. Windows 可选择「关联歌词/封面」或「补传附件」，上传前检查文件名对应关系。
5. 手机版在云端曲库点「一键下载全部歌曲」，确认扫描结果，再授权本地文件夹并开始。下载保留上传序号及目录；同名文件跳过，不覆盖。任务期间保持应用打开。
6. 用曲间连接相同目录并同步即可播放，或导入已下载的本地音乐文件夹。

应用本身不提供音乐下载源。云端删除不会删除本地原文件，但可能无法在服务端恢复。Android 端单文件上传上限为 512 MiB。批量任务中失败项可以重试。

## 构建

Android：JDK 17 / SDK 35 / Gradle 8.9，运行 `gradle :app:assembleDebug`。
Windows：源码在 `windows/`（构建时包含 AboutPage.cs，并将 MusicVault.ico、developer_avatar.jpg 作为同名内嵌资源），使用 .NET Framework 4.x C# 编译器及 WPF、System.Net.Http、System.Xml.Linq、System.Security、Windows Forms、System.Drawing 等程序集。

## 使用许可

本项目自产源码和发布的软件采用 [PolyForm Noncommercial 1.0.0](LICENSE) 许可证。个人学习、研究、爱好和其他非商业用途，可免费使用、修改、分享与再分发；再分发时依许可证保留原有版权和许可声明。商业用途须另行取得授权。第三方组件仍按各自许可证使用。具体条款以 LICENSE 为准。
