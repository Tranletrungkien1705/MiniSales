declare module './vinacore-ui/styles/vinacore-responsive.css';
declare module '../vinacore-ui/styles/vinacore-responsive.css';

declare module './vinacore-ui/components/VinaWorkflowMap' {
  import React from 'react';
  export const VinaWorkflowMap: React.FC<any>;
}

declare module './vinacore-ui/components/VinaWorkflowMap.jsx' {
  import React from 'react';
  export const VinaWorkflowMap: React.FC<any>;
}

declare module './vinacore-ui/components/VinaPageExportContext' {
  import React from 'react';
  export const VinaPageExportProvider: React.FC<{ children: React.ReactNode }>;
  export function useVinaPageExportContext(): { exportConfig: any; setExportConfig: (c: any) => void };
  export function useVinaPageExport(config: any, deps?: any[]): void;
}

declare module './vinacore-ui/index.js' {
  import React from 'react';
  export const VinaI18nProvider: React.FC<any>;
  export const VinaLanguageSwitcher: React.FC<any>;
  export function useVinaI18n(): any;
  export const VinaWorkflowMap: React.FC<any>;
  export const VinaCopilotDrawer: React.FC<any>;
  export const VinaAppShell: React.FC<any>;
  export const VinaMobileDrawer: React.FC<any>;
  export const VinaExportBar: React.FC<any>;
  export const VinaDataGrid: React.FC<any>;
  export const VinaAvatar: React.FC<any>;
  export const VinaImageUploader: React.FC<any>;
  export const VinaAppSwitcherButton: React.FC<any>;
  export const VinaNotifBell: React.FC<any>;
  export const VinaRowDetailHost: React.FC<any>;
  export const VinaPageExportProvider: React.FC<{ children: React.ReactNode }>;
  export function useVinaPageExportContext(): { exportConfig: any; setExportConfig: (c: any) => void };
  export function useVinaPageExport(config: any, deps?: any[]): void;
}

declare module '*vinacore-ui/index.js' {
  import React from 'react';
  export const VinaI18nProvider: React.FC<any>;
  export const VinaLanguageSwitcher: React.FC<any>;
  export function useVinaI18n(): any;
  export const VinaWorkflowMap: React.FC<any>;
  export const VinaCopilotDrawer: React.FC<any>;
  export const VinaAppShell: React.FC<any>;
  export const VinaMobileDrawer: React.FC<any>;
  export const VinaExportBar: React.FC<any>;
  export const VinaDataGrid: React.FC<any>;
  export const VinaAvatar: React.FC<any>;
  export const VinaImageUploader: React.FC<any>;
  export const VinaAppSwitcherButton: React.FC<any>;
  export const VinaNotifBell: React.FC<any>;
  export const VinaRowDetailHost: React.FC<any>;
  export const VinaPageExportProvider: React.FC<{ children: React.ReactNode }>;
  export function useVinaPageExportContext(): { exportConfig: any; setExportConfig: (c: any) => void };
  export function useVinaPageExport(config: any, deps?: any[]): void;
}

declare module '*vinacore-ui/components/VinaWorkflowMap' {
  import React from 'react';
  export const VinaWorkflowMap: React.FC<any>;
}

declare module '*vinacore-ui/components/VinaSkyTopbar.jsx' {
  import React from 'react';
  export const VinaSkyTopbar: React.FC<any>;
  export default VinaSkyTopbar;
}
