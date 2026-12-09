import React, { useRef } from 'react';

interface BackdropProps {
  className: string;
  onClose: () => void;
  role?: string;
  ariaModal?: boolean;
  children: React.ReactNode;
}

export const ModalBackdrop: React.FC<BackdropProps> = ({
  className,
  onClose,
  role,
  ariaModal,
  children,
}) => {
  const downOnBackdrop = useRef(false);

  return (
    <div
      className={className}
      role={role}
      aria-modal={ariaModal}
      onMouseDown={(e) => {
        downOnBackdrop.current = e.target === e.currentTarget;
      }}
      onClick={(e) => {
        if (downOnBackdrop.current && e.target === e.currentTarget) {
          onClose();
        }
        downOnBackdrop.current = false;
      }}
    >
      {children}
    </div>
  );
};
