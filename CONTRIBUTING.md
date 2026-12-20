# 参与贡献 · Contributing

[简体中文](README.md) · [English](README.en.md) · [源码地图 / Test commands](docs/source-map.md)

## 反馈一个具体问题

写下你点了哪里、期待发生什么、实际看到什么，以及能否重复。附上飞地和 Windows 版本、手机系统、连接方式。如果涉及显示，请补充缩放比例。**请先移除**设备标识、配对码、地址、用户名、私人通知、聊天和剪贴板内容。安全敏感问题请勿在公开议题中提交可利用的细节。

## 提交改动

1. 新建分支，一个改动聚焦一个问题。在提交前写下影响范围、验收条件、回退办法。修复缺陷时补一个能在旧版复现故障的测试。
2. 运行 [Windows 构建](docs/quickstart.md)和[相关测试](docs/source-map.md)。改键盘、焦点、鼠标或共用控制通道时，同时检查返回、主页和最近任务。改菜单要验证键盘导航与焦点恢复。
3. 记录环境、步骤、结果和未测项，分开列出模拟和真机证据。仅涉及文档时，检查链接和示例，无需更新版本。产品变更由维护者统一协调版本及变更记录。
4. 执行 `git diff --check`。不要提交本机配置、调试记录、签名密钥、第三方程序或私人画面。引入依赖时请提交来源与许可。不要改写已发布历史。
5. 在拉取请求中说明风险、是否需要额外权限和如何回退。核心功能仍未验证时，保持草稿状态。

## Reporting a problem

Describe the action, expected behavior, actual result and reproducibility. Include Enclave, Windows and phone OS versions, the transport and, for display problems, scaling. Remove device IDs, pairing codes, addresses, user names, notifications, chats and clipboard content first. Keep sensitive security details out of public issues.

## Sending a change

1. Use a topic branch. State the impact, acceptance criteria and rollback plan. For a bug fix, add a regression test that reproduces the failure on the previous code.
2. [Build on Windows](docs/quickstart.en.md) and run the [relevant checks](docs/source-map.md). For keyboard, focus, pointer or shared control changes, verify Back, Home and Recents too. Check keyboard navigation and focus restoration for menus.
3. Include the environment, steps, results and anything untested. Distinguish hardware evidence from simulations. For documentation, check links and examples. Maintainers coordinate version and release notes.
4. Run `git diff --check`. Keep local settings, logs, signing keys, third-party executables and personal captures out of Git. Document dependency origins and terms. Preserve published history.
5. Include risks, permissions and rollback steps in the pull request. Keep it in draft while critical paths remain unverified.

本项目接收按 [GPL-3.0-only](LICENSE) 提交的原创代码。Please submit only code you can contribute under the project license.
