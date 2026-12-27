import DefaultTheme from 'vitepress/theme-without-fonts'
import './style.css'
import Layout from './Layout.vue'
import Download from './Download.vue'

import { reactive } from 'vue'
import defaults from '../product.json'

export default {
  extends: DefaultTheme,
  Layout,
  enhanceApp({ app }) {
    app.config.globalProperties.$spec = reactive({ ...defaults })
    app.component('ReleaseDownload', Download)
  }
}
