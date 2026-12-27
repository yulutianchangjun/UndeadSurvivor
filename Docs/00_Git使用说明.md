# Git 使用说明（Unity 工程）

> 本工程的 Git 仓库已初始化，默认分支 `main`。日常只需要记住「哪些要提交、哪些不用提交、常用几条命令」。

## 1. 已配置的忽略规则

根目录 `.gitignore` 已按 Unity 官方模板编写：

| 目录/文件 | 是否提交 | 原因 |
| --- | --- | --- |
| `Assets/` 及其所有 `*.meta` | ✅ 必须提交 | 游戏源码与资源；`.meta` 保存 GUID，缺了会导致引用丢失 |
| `Packages/manifest.json`、`packages-lock.json` | ✅ 必须提交 | 依赖清单与解析结果 |
| `ProjectSettings/` | ✅ 必须提交 | 输入、管线、场景列表、物理等工程设置 |
| `Docs/` | ✅ 提交 | 设计与说明文档 |
| `.gitignore`、`.gitattributes` | ✅ 提交 | 忽略规则与二进制声明 |
| `Library/`、`Temp/`、`Logs/`、`UserSettings/`、`obj/`、`Build*/` | ❌ 忽略 | Unity 自动生成，可随时重建；体积大且机器相关 |
| `*.csproj`、`*.sln`、`.vs/`、`.idea/` | ❌ 忽略 | IDE 工程文件由 Unity 重新生成 |
| `.workbuddy/` | ❌ 忽略 | AI 工作记录 |

关键原则：

- **`.meta` 必须和资源一起提交**，不能只提交 PNG 不提交 PNG.meta。
- 不要提交 `Library/`，换电脑后 Unity 会重新生成（首次打开会慢一些，属正常现象）。
- 二进制资源（png、wav）、场景文件无法逐行合并，尽量一次提交只改同一块内容，冲突时优先「取其一」再重新配置。

## 2. 常用命令

```bash
# 查看状态（哪些改动还没提交）
git status

# 查看改动内容
git diff

# 把改动加入暂存区（. 表示当前目录全部）
git add .

# 提交一次版本（信息写清楚本阶段做了什么）
git commit -m "阶段二：核心框架与玩家组件群"

# 查看提交历史（一行版）
git log --oneline

# 撤销「还没 add」的某个文件修改（谨慎）
git restore path/to/file.cs

# 撤销「已经 add」的暂存
git restore --staged path/to/file.cs
```

## 3. 远程备份（可选，推荐）

本地提交只存在本机，建议之后推到 GitHub/Gitee/公司私有仓库：

```bash
# 在代码托管平台新建一个「空仓库」，然后关联并推送
git remote add origin <仓库地址>
git push -u origin main
```

仓库体积说明：当前 PNG 都很小（几十 KB），**不需要 Git LFS**。如果以后加入大量音频、高清图、视频（单个文件超过 10~50MB），再安装 `git lfs` 并对相应后缀启用。

## 4. 每个阶段推荐的提交方式

1. 让工程在 Unity 中先编译通过（Console 无红色报错）。
2. `git status` 确认没有把 `Library/` 之类的目录带进来。
3. 一次提交只包含一个阶段/一个主题，信息参考：
   - `阶段一：工程勘察与架构设计文档`
   - `阶段二：Core 框架 + 玩家组件群 + URP 2D 场景（测试通过）`
4. 出现问题时可以 `git log` 找到上一个正常版本，用 `git restore` 或新建分支排查，不必手动备份整个工程。

## 5. 关于场景/预制体合并冲突

`.unity` 场景、`.prefab`、`.asset` 都是文本 YAML，同一个人开发一般不会冲突；多人同时改同一个场景时会冲突，处理方式是：

- 协商好由一个人保留场景修改，另一个人用 `git checkout --theirs`/手工重新应用；
- 不要用「逐行合并」去硬合场景文件。

（如需更专业的合并，可安装 Unity 官方 `UnityYAMLMerge` 工具，后续多人协作再配置。）
