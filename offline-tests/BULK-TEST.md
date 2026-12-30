# Android 1.0.1 批量下载测试
- BulkDownloadTest.java 与生产 DownloadOrder / BatchPlan / BatchEngine 编译到临时 classes 目录，用 JDK 17 执行 com.xz1.musicvault.BulkDownloadTest；40 项检查通过。
- MockWebDav.java 仅用于独立测试 APK。将源项目复制到测试目录，applicationId 改为 com.xz1.musicvault.test，在测试副本 DavClient 的 OkHttp.Builder 中 addInterceptor(new MockWebDav())，测试副本 MainActivity 使用 https://mock.invalid/Music/ 和虚拟账户。此拦截器禁止所有其他主机，不向真实服务请求。不要把 mock 写进生产 app/src。
- 测试模拟器首次扫描 4 首静音 WAV 和 3 个附件，预计 62.8 KiB，选择独立测试文件夹后 7 个文件全部完成。实际 GET 顺序：1. Sample.wav → 1. Sample.lrc → 1. Sample.tlyric.lrc → 封面.png → 2. Sample.wav → 10. Sample.wav → Unnumbered.wav；无关联 unrelated.txt 未下载。文件名及 Artist/Album 目录保持原样。
- 真实手机、用户云盘未连接或测试。生产 APK 没有测试拦截器。
