import type React from 'react';

export interface VinaCopilotDrawerProps {
  apiBase?: string;
  botName?: string;
  roleLabel?: string;
  providerLabel?: string;
  suggestedPrompts?: string[];
  welcomeMessage?: string;
  authToken?: string | null;
  defaultOpen?: boolean;
  onActionConfirmed?: ((data: any) => void) | null;
}

export const VinaCopilotDrawer: React.FC<VinaCopilotDrawerProps>;
