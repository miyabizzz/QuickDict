# 自行维护 QuickDict 文档

网站从 `website` 分支的 `/docs` 发布。编辑 `QuickDict-Docs` 里的源文件，构建后把生成的 `docs/docs` 一起提交。请保留官网首页 `docs/index.html`、域名文件 `docs/CNAME` 和 `docs/.nojekyll`。

## 第一次准备

安装 Git 和 Node.js 22 或 24。用已登录 GitHub 的 Git 客户端，在存放项目的父目录打开 PowerShell。

```powershell
git clone --branch website https://github.com/miyabizzz/QuickDict.git QuickDict-Web
Set-Location QuickDict-Web
git switch -c codex/docs-edit
Set-Location QuickDict-Docs
npm ci
npm run dev
```

打开终端显示的本机地址，进入 `/docs/`。保持终端运行，保存 Markdown 后浏览器会自动刷新。

## 改哪里

| 需要修改 | 相对 QuickDict-Docs 的文件 |
| --- | --- |
| 文档首页卡片 | `index.md` |
| 文档首页的「进入文档」和下载按钮 | `.vitepress/theme/Layout.vue` |
| 查词、收藏、组件更新 | `guide/lookup.md`、`guide/favorites.md`、`guide/update.md` |
| 长文阅读与短语点查 | `guide/offline.md` 和 `public/phrase-source.png` |
| 常见问题、隐私说明 | `faq.md`、`privacy.md` |
| 导航、侧栏和搜索词 | `.vitepress/config.mjs` |
| 字符上限、历史条数等共用参数 | `.vitepress/product.json` |
| 官网首页 | `../docs/index.html` |

例如修改组件说明时，打开 `guide/update.md`，编辑标题下面的文字。

```md
## 本地导入 {#transfer}

点「本地导入」，选择组件包。详见[离线翻译引擎](./engines)。
```

保留 `{#transfer}`，软件中的帮助链接才能定位到此处。其他已被引用的标题改名时，也要保留旧锚点。新增页面时，在 `guide` 新建 Markdown 文件，再把路径加到侧栏。

正式版版本号、下载地址和文件大小来自 GitHub Releases。软件的功能限制和默认时长需要单独更新 `.vitepress/product.json`。改完重新构建，让页面初始值、搜索索引和在线参数保持一致。

## 构建和发布

在预览终端按 Ctrl+C 停止服务。以下命令从 `QuickDict-Docs` 执行，构建成功后再提交。

```powershell
npm run build
node --test tests/release.test.mjs
git status --short
```

确认构建和测试通过。仅修改文档时，在同一目录执行以下命令。若改了官网首页，在检查暂存区之前另执行 `git add -- ../docs/index.html`。

```powershell
git add -A -- . ../docs/docs
git diff --cached --stat
```

核对暂存列表，包含旧资源的删除和新资源的增加，排除临时截图等无关文件。提交标题按实际内容填写。

```powershell
git commit -m "更新组件管理说明"
git push -u origin HEAD
```

推送 `codex/` 开头的分支后，等待 GitHub Actions 创建 PR。确认作者是 `github-actions[bot]`，目标分支是 `website`。如果目标是 `main`，点标题旁的 Edit，将 base 改为 `website`。在 Files changed 核对变更范围。合并后等 Pages 部署成功，再访问[线上文档](https://quickdict.potatohub.top/docs/)。

## 下次修改

从 QuickDict-Web 根目录执行。为每次修改使用新的分支名，随后重复编辑和发布步骤。

```powershell
git switch website
git pull --ff-only origin website
git switch -c codex/docs-edit-2
Set-Location QuickDict-Docs
npm ci
npm run dev
```
