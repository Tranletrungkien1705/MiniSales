import type React from 'react';

export const VINACORE_CONSENT_POLICY_VERSION: string;

export function validateVinaConsentState(consentProfileAndLogin: boolean): {
  valid: boolean;
  message: string | null;
};

export function submitVinaConsent(
  apiBase: string,
  payload: {
    userId?: string | null;
    email: string;
    fullName: string;
    phone?: string | null;
    role?: string | null;
    systemCode?: string;
    consentProfileAndLogin: boolean;
    consentPreferencesAndAiHistory: boolean;
  }
): Promise<any>;

export interface VinaConsentCheckboxProps {
  consentProfileAndLogin?: boolean;
  consentPreferencesAndAiHistory?: boolean;
  onChangeTier1?: (checked: boolean) => void;
  onChangeTier2?: (checked: boolean) => void;
  onChange?: (state: {
    consentProfileAndLogin: boolean;
    consentPreferencesAndAiHistory: boolean;
  }) => void;
  showError?: boolean;
  policyVersion?: string;
  disabled?: boolean;
}

export const VinaConsentCheckbox: React.FC<VinaConsentCheckboxProps>;
