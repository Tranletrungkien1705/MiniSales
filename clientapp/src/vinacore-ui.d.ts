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

declare module './vinacore-ui/index.js' {
  import React from 'react';
  export const VinaWorkflowMap: React.FC<any>;
  export const VinaCopilotDrawer: React.FC<any>;
  export const VinaConsentCheckbox: React.FC<any>;
  export const VinaAppShell: React.FC<any>;
  export const VinaMobileDrawer: React.FC<any>;
  export const VinaExportBar: React.FC<any>;
  export const VinaDataGrid: React.FC<any>;
  export function submitVinaConsent(apiBase: string, payload: any): Promise<any>;
}

declare module '*vinacore-ui/index.js' {
  import React from 'react';
  export const VinaWorkflowMap: React.FC<any>;
  export const VinaCopilotDrawer: React.FC<any>;
  export const VinaConsentCheckbox: React.FC<any>;
  export const VinaAppShell: React.FC<any>;
  export const VinaMobileDrawer: React.FC<any>;
  export const VinaExportBar: React.FC<any>;
  export const VinaDataGrid: React.FC<any>;
  export function submitVinaConsent(apiBase: string, payload: any): Promise<any>;
}

declare module '*vinacore-ui/components/VinaWorkflowMap' {
  import React from 'react';
  export const VinaWorkflowMap: React.FC<any>;
}
