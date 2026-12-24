import React from 'react';
import ReactDOM from 'react-dom/client';
import './vinacore-ui/styles/vinacore-responsive.css';
import App from './App';
import '@fontsource-variable/saira/wght.css';
import './index.css';
import { VinaI18nProvider } from './vinacore-ui/index.js';

ReactDOM.createRoot(document.getElementById('root')!).render(
  <React.StrictMode>
    <VinaI18nProvider>
      <App />
    </VinaI18nProvider>
  </React.StrictMode>
);
