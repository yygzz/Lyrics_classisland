# 媒体歌词 · ClassIsland 插件

在 ClassIsland 主界面显示 Windows 当前媒体会话的歌曲信息、专辑封面、播放进度和同步歌词。支持本地 `.lrc` 与 LRCLIB 在线歌词，针对 ClassIsland 2.1.0.1 的 Avalonia 插件接口开发。

## 安装

1. 打开 ClassIsland → 应用设置 → 插件。
2. 在更多设置中选择“从本地安装”。
3. 选择 `MediaLyricsPlugin.cipx`，安装后重启 ClassIsland。
4. 进入主界面编辑模式，添加“媒体歌词”组件。

## 使用

- 在任意支持 Windows 系统媒体会话的播放器中播放歌曲，组件会自动显示媒体信息。
- 组件外观跟随主界面主题：文字颜色继承主界面、进度条使用主题强调色，明暗主题无需单独配置。
- 打开 ClassIsland 设置 → 媒体歌词，可配置全局歌词来源、默认显示和高级性能参数。
- 在组件设置面板中，可将显示设置切换为跟随全局，或为当前组件单独设置字号、封面、进度和空闲隐藏。

## 歌词来源

歌词按以下优先级加载：

1. 本地歌词目录中的 `.lrc` 文件（默认为 `文档\Lyrics`，可在插件设置中修改）。
2. LRCLIB 在线歌词。

本地歌词支持 UTF-8、UTF-16 和常见 GBK 编码，可递归搜索子目录。推荐文件名：

```text
歌手 - 歌曲名.lrc
```

也可以在 LRC 元数据中写入：

```text
[ti:歌曲名]
[ar:歌手]
[al:专辑]
```

在线歌词默认开启。查询时会将歌曲名、歌手、专辑和时长发送给 LRCLIB；如不希望发送这些信息，可在插件设置中关闭在线歌词。

## 高级设置

- **封面超时**：默认 1500 ms。封面读取卡住时不会阻塞歌曲信息；修改会应用到后续封面加载。
- **歌词请求超时**：默认 6 秒；修改会应用到后续歌词请求。
- **进度刷新间隔**：默认 250 ms；修改最多在当前刷新周期后生效。
- **歌词偏移**：正值让歌词更早出现，负值让歌词更晚出现。

## 常见问题

### 有歌曲信息但没有歌词

Windows 系统媒体会话通常不提供播放器歌词。插件会尝试匹配本地 LRC 和 LRCLIB；如果都没有收录，可自行准备 `.lrc` 文件并加入本地歌词目录。

### 封面没有显示

部分播放器的封面流可能长时间不响应。插件会在超时后放弃本次加载，但歌曲信息和歌词仍会正常显示；切换歌曲后会重新尝试。

### 长标题显示不完整

组件采用 ClassIsland 的紧凑横向布局，长标题和长歌词会单行省略。将鼠标悬停在对应文字上可查看完整内容。

## 开发

需要 .NET 8 SDK。

```bash
dotnet restore MediaLyricsPlugin.csproj
dotnet build MediaLyricsPlugin.csproj -c Release
dotnet test MediaLyricsPlugin.Tests/MediaLyricsPlugin.Tests.csproj -c Release
```

构建后会生成 `cipx/MediaLyricsPlugin.cipx`。
