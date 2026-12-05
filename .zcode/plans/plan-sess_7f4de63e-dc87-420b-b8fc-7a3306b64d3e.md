# 媒体歌词组件：间距对齐打磨 + 设置个性化

## Context

实际渲染截图显示组件可用但细节别扭：进度条紧贴文字且下缘贴死组件底边、标题与副标题过于拥挤、副标题"许茹芸 · 泪海"专辑名与歌名重复。用户希望打磨间距与对齐，并在设置页加入四类个性化（全部支持组件级"跟随全局"覆盖）：字号字重类、副标题内容、封面样式、进度条高度。

现有模式已确立：全局默认在 `PluginSettings`（非空值 + Clamp），组件覆盖在 `MediaLyricsSettings`（nullable），经 `EffectiveMediaLyricsSettings.Resolve` 合并，`MediaLyricsViewModel.ApplyVisualSettings` 应用。新选项完全沿用该模式。

## 1. 间距与对齐修复（视觉）

`Views/MediaLyricsComponent.axaml` + `Styles/MediaLyrics.axaml`：
- 进度条加呼吸空间：`ProgressBar.media-progress` 样式加 `Margin="0,3,0,1"`（文字与进度条间 3px、底边留 1px，不再贴死）
- 标题/副标题 StackPanel `Spacing` 2→3
- 副标题去重（VM 逻辑）：专辑名与歌名（或歌手名）相同时不再重复显示，如"许茹芸 · 泪海"→"许茹芸"

## 2. 新个性化设置（数据层）

**`Models/PluginSettings.cs`** 新增（含 Clamp + ResetToDefaults）：
- `TitleFontSize`（double，默认 14，12–18）
- `LyricsSemiBold`（bool，默认 true）
- `LyricAlignment`（int，默认 0：0=右对齐 1=左对齐，0–1）
- `SubtitleMode`（int，默认 0：0=歌手·专辑 1=仅歌手 2=仅专辑 3=隐藏，0–3）
- `CoverSize`（double，默认 32，20–40）
- `CoverCornerRadius`（double，默认 8，0–16，仅全局）
- `ProgressHeight`（double，默认 3，2–6，仅全局）

**`Models/MediaLyricsSettings.cs`** 新增 nullable 覆盖：`TitleFontSize?`、`LyricsSemiBold?`、`LyricAlignment?`、`SubtitleMode?`、`CoverSize?`（setter 同样 Clamp）。

**`Services/EffectiveMediaLyricsSettings.cs`**：记录扩展上述字段，`Resolve` 按现有 `??` 模式合并；`CoverCornerRadius`/`ProgressHeight` 直接取全局。

## 3. ViewModel（`ViewModels/MediaLyricsViewModel.cs`）

- 新增绑定属性：`TitleFontSize`(14)、`LyricsFontWeight`(Avalonia `FontWeight.SemiBold`)、`LyricsAlignment`(`TextAlignment.Right`)、`CoverSize`(32)、`CoverCornerRadius`(8)、`ProgressHeight`(3)——初始值与全局默认一致（测试不 Start 也正确）
- `ApplyVisualSettings` 应用全部新值；`SubtitleMode`/字号变化时同步调 `UpdateMediaSubtitle`
- `UpdateMediaSubtitle` 按 SubtitleMode 生成，并对 artist/album/title 做 ordinal 忽略大小写去重
- `LyricAlignment` 映射：0→Right、1→Left

## 4. 组件视图绑定（`Views/MediaLyricsComponent.axaml`）

- 标题 `FontSize="{Binding ViewModel.TitleFontSize}"`（替换样式固定值；样式保留 14 兜底）
- 歌词 `FontWeight="{Binding ViewModel.LyricsFontWeight}"`、`TextAlignment="{Binding ViewModel.LyricsAlignment}"`（FontSize 绑定保留）
- 封面 Border `Width/Height="{Binding ViewModel.CoverSize}"`、`CornerRadius="{Binding ViewModel.CoverCornerRadius}"`（媒体样式里的固定 CornerRadius 8 保留兜底）
- 进度条 `Height="{Binding ViewModel.ProgressHeight}"`

## 5. 设置界面

**`Views/MediaLyricsSettingsPage.axaml`** 分节重组（IconText 头从 3 个变 4 个）：
- 歌词来源（不变：在线歌词/本地目录/偏移）
- **文字显示**（新）：默认标题字号 slider、默认歌词字号 slider（现有）、歌词加粗 Toggle、歌词对齐 ComboBox（右/左，`SelectedIndex="{Binding Settings.LyricAlignment}"`）、副标题内容 ComboBox（歌手·专辑/仅歌手/仅专辑/不显示）
- **封面与进度**：默认显示封面（现有）、封面大小 slider、封面圆角 slider、默认显示进度（现有）、进度条高度 slider、默认无媒体时隐藏（现有）
- 高级（不变：3 个超时 + 恢复默认）

**`ViewModels/MediaLyricsComponentSettingsViewModel.cs`** + **`Views/MediaLyricsSettingsControl.axaml`**：按现有 FollowGlobal/Effective 成对模式新增 5 组覆盖项：标题字号（slider 12–18）、歌词加粗（双 Toggle）、歌词对齐（ComboBox）、副标题内容（ComboBox）、封面大小（slider 20–40）；`RaiseAll` 扩展。

## 6. 测试同步（`MediaLyricsPlugin.Tests/`）

- `MediaLyricsSettingsTests`：Clamp 测试补新字段；`EffectiveSettings` 测试补覆盖/继承断言；Reset 测试补新默认值
- `MediaLyricsViewModelTests`：补默认值断言（TitleFontSize 14、CoverSize 32 等）
- `ComponentBindingTests`：页面测试改为 4 个分节（歌词来源/文字显示/封面与进度/高级）+ 17 个 SettingsExpander；组件外观测试补 title.FontSize==14
- `PluginPackageTests`：version 断言 1.2.0.0→1.3.0.0

## 7. 文档与版本

- `README.md`：使用节补充个性化说明（字号字重/副标题内容/封面大小圆角/进度条高度，组件级可覆盖）
- `manifest.yml`：version 1.3.0.0，description 追加"支持自定义标题与歌词字号字重、副标题内容、封面大小圆角与进度条高度"
- `MediaLyricsPlugin.csproj`：Version 1.3.0.0

## 验证

1. `dotnet build MediaLyricsPlugin.Tests/MediaLyricsPlugin.Tests.csproj -c Release`（用 `E:\opencode\.dotnet`，0 警告）
2. `dotnet test ... -c Release` 全量通过（现基线 43 个，新增断言后预计 43+）
3. `cipx/MediaLyricsPlugin.cipx` 重新生成，解包核对 manifest version=1.3.0.0
4. 极端参数高度审计：标题 18 + 封面 40 + 进度条 6 时总高 ≤ 51 条带约束由现有 `Component_FitsClassIslandStripConstraints`（默认值路径）守护
