# QuickDict 文档维护

使用 Node.js 22 或更新的兼容版本，在 QuickDict-Docs 中运行 npm ci 和 npm run dev，访问终端显示的 /docs/ 地址。

在 website 的开发分支中修改 Markdown，运行 npm run build 生成 ../docs/docs/。将源码和生成目录一起提交 PR。发布源是 website 的 /docs，根目录的 index.html、CNAME 和 .nojekyll 需要保留。

正式版版本、便携包链接与大小由 GitHub Releases 提供。功能限制、系统要求与默认时长由 .vitepress/product.json 统一维护。修改后运行 npm run build 并提交生成目录。页面运行时读取 /docs/product.json，文档在请求失败时使用构建快照。
