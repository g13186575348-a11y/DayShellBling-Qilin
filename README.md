# DayShell Bling Pointer · 麒麟

Windows 自绘指针 overlay：虹彩渐变箭头、星光拖尾与点击爆发，透明置顶、点击穿透。

## 核心功能
- 跟随真实鼠标，`--demo` 虚拟指针演示
- `--color` 多色与运行时按键切色
- `--hide-system` 空白系统光标（退出恢复）、`--stats` 帧统计 JSON、`--help` / `--json`

## 状态
现行版 v0.2.0-small-color（2026-12-17，真机 71.6fps 演示读数）。零素材、全部自绘。

## 打开 / 构建
Windows 上用 .NET Framework csc + WPF 引用编译 `BlingPointer.cs`（命令见原工程说明，目标 winexe）；`autostart/` 为可选开机自启脚本（路径已改相对定位，启用前自行核对）。

## 许可
MIT，见 [LICENSE](LICENSE)；第三方来源见 [NOTICE.md](NOTICE.md)。
