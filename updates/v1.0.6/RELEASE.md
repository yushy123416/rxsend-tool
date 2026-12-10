# RXSend Tool v1.0.6

**RXSEND 轻量游戏工具箱 · 回合计时 · 服务器信息 · 屏幕准星 · 自动进服 · 广播模板**

## 本次更新

- 回合计时卡片、服务器列表和服务器信息页新增对局类型。
- 悬浮计时窗新增“回合模式”组件，默认位于右侧回合阶段上方，支持独立调整位置、字号和显隐；旧布局自动补充新组件，保留其他组件设置。
- 修复仅回合模式变化时，悬浮计时窗可能未及时刷新的问题。
- NVIDIA 滤镜页新增实验性“保护 GMod 会话”和“还原 Overlay”，支持原文件备份、保护更新和还原，目前仅适配已核对的 NVIDIA App 11.0.9 Overlay 文件。
- 修复了启动gmod及nv滤镜后运行涉及硬件加速的软件会导致gmod失去nv滤镜的问题
- NVIDIA 驱动兼容配置调整为仅修改 Ansel 白名单许可，并保留旧版备份还原支持。

## 下载

- [RXSendTool.exe · Gitee 镜像](https://gitee.com/ysyyyy/rxsend-tool/raw/main/updates/v1.0.6/RXSendTool.exe)
- [RXSendTool.exe · GitHub](https://github.com/yushy123416/rxsend-tool/releases/download/v1.0.6/RXSendTool.exe)
- [Windows 完整发布包](https://github.com/yushy123416/rxsend-tool/releases/download/v1.0.6/RxToolbox-1.0.6-Windows.zip)

> 系统要求：Windows 10 / 11，.NET Framework 4.8。当前构建为 x86，可在 32 位和 64 位 Windows 上运行。自动进服和“启动 GMod”需要 Steam 可用。

## 升级说明

- v1.0.3 起，程序先显示更新公告，由用户确认后下载、校验并安装重启；也可退出旧版后直接运行新版 EXE。旧版仍按其原有更新逻辑升级。
- 首次启动会迁移原有连接设置与服务器选择；自定义信息接口的加密设置绑定当前 Windows 用户。
- 重复启动时，可选择关闭上一个程序再打开当前版本；旧实例的监听任务与悬浮窗会停止。
- 玩家在线时长为服务器返回的本次连接时长，不代表 Steam 累计游戏时间；服务器未开放玩家查询时无法展示明细。
- 地址加密与混淆用于降低意外暴露和静态提取的便利性，不能阻止运行时分析或网络连接观察，也不会清除旧版本已公开的地址。
- NVIDIA 滤镜仍为实验性功能，配置成功不代表所有驱动、游戏或滤镜组合均可用。
- GMod 全屏叠加默认关闭，仅支持 Windows 64 位 GMod / DirectX 9；启用前必须确认风险，可能被反作弊拦截或引起崩溃、覆盖层冲突，不保证服务器兼容性。

## 文档与许可

- [使用说明](https://github.com/yushy123416/rxsend-tool/blob/v1.0.6/README.md)
- [更新日志](https://github.com/yushy123416/rxsend-tool/blob/v1.0.6/README.md#更新日志)
- 项目采用 [GPL-3.0-only](https://github.com/yushy123416/rxsend-tool/blob/v1.0.6/LICENSE)，第三方来源及许可见 [THIRD-PARTY-NOTICES.md](https://github.com/yushy123416/rxsend-tool/blob/v1.0.6/THIRD-PARTY-NOTICES.md)。