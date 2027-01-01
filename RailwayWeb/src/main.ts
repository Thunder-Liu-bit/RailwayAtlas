import { createApp } from 'vue'
import App from './App.vue'
import './style.css'
import { report, start } from './state'

const app = createApp(App)
app.config.errorHandler = report
app.mount('#app')
void start()
