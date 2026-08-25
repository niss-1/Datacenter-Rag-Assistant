import ReactDOM from 'react-dom/client'
import App from './App.jsx'
import './index.css'

// StrictMode kaldırıldı: geliştirmede stream/çift-effect yan etkilerini önlemek için
ReactDOM.createRoot(document.getElementById('root')).render(<App />)
