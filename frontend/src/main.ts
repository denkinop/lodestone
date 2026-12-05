import { createApp } from 'vue'
import App from './App.vue'
import { initializeAppearance } from './theme'
import './style.css'

initializeAppearance()
createApp(App).mount('#app')
