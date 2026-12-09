import React, { useEffect, useState } from 'react';
import { apiFetch, downloadBinary } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { ModalBackdrop } from './BackdropModal';

interface XmlTt78ModalProps {
  invoiceNo: string | null;
  onClose: () => void;
  onUpdated?: () => void;
}

export const XmlTt78Modal: React.FC<XmlTt78ModalProps> = ({ invoiceNo, onClose, onUpdated }) => {
  const { openLogin, showFlash } = useAuth();
  const [xml, setXml] = useState('');
  const [validation, setValidation] = useState<{
    passedCount: number;
    totalCount: number;
    allPassed: boolean;
    checks: { id: number; name: string; passed: boolean }[];
  } | null>(null);
  const [loading, setLoading] = useState(false);

  useEffect(() => {
    if (!invoiceNo) return;
    setLoading(true);
    Promise.all([
      fetch(`/api/v1/invoices/${encodeURIComponent(invoiceNo)}/xml`, { credentials: 'same-origin' }).then((r) => r.text()),
      apiFetch<any>(`/api/v1/invoices/${encodeURIComponent(invoiceNo)}/validate-tt78`, { method: 'POST' }, () => openLogin()),
    ])
      .then(([xmlText, val]) => {
        setXml(xmlText);
        setValidation(val);
      })
      .catch((e: Error) => showFlash(false, e.message))
      .finally(() => setLoading(false));
  }, [invoiceNo, openLogin, showFlash]);

  if (!invoiceNo) return null;

  const handleSendHilo = async () => {
    try {
      const r = await apiFetch<any>(
        `/api/v1/invoices/${encodeURIComponent(invoiceNo)}/send-hilo`,
        { method: 'POST' },
        () => openLogin()
      );
      showFlash(true, `Đã ký số XAdES-BES & đẩy Hilo CQT (${r.cqtCode})`);
      const val = await apiFetch<any>(`/api/v1/invoices/${encodeURIComponent(invoiceNo)}/validate-tt78`, { method: 'POST' }, () => openLogin());
      setValidation(val);
      onUpdated?.();
    } catch (e: any) {
      showFlash(false, e.message);
    }
  };

  return (
    <ModalBackdrop className="modal-bg" onClose={onClose}>
      <div className="modal" role="dialog" aria-modal="true" style={{ width: 'min(820px, 100%)' }}>
        <div className="modal-head">
          <h2>Kiểm định Hóa đơn Điện tử TT78 2.1.0 — {invoiceNo}</h2>
          <button type="button" className="btn xs gray" onClick={onClose}>Đóng</button>
        </div>
        <div className="modal-body">
          {loading ? (
            <div className="muted">Đang tải XML & kiểm định 12 tiêu chí TT78...</div>
          ) : (
            <>
              {validation && (
                <div style={{ marginBottom: 14 }}>
                  <div className="row" style={{ justifyContent: 'space-between', marginBottom: 8 }}>
                    <strong>Kết quả kiểm định chuẩn TT78 2.1.0</strong>
                    <span className={`badge ${validation.allPassed ? 'success' : 'warning'}`}>
                      Đạt {validation.passedCount} / {validation.totalCount} tiêu chí
                    </span>
                  </div>
                  <div className="form-grid" style={{ gap: '6px 12px' }}>
                    {validation.checks.map((c) => (
                      <div key={c.id} className="dl-item" style={{ padding: '6px 10px', display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                        <span style={{ fontSize: 12 }}>{c.id}. {c.name}</span>
                        <span className={`badge ${c.passed ? 'success' : 'danger'}`}>{c.passed ? 'Đạt' : 'Thiếu'}</span>
                      </div>
                    ))}
                  </div>
                </div>
              )}

              <div className="section-h">Nội dung XML TT78 2.1.0 (&lt;HDon&gt;)</div>
              <pre className="xml-box mono">{xml}</pre>
            </>
          )}
        </div>
        <div className="modal-foot">
          <button
            type="button"
            className="btn ghost sm"
            onClick={() => downloadBinary(`/api/v1/invoices/${encodeURIComponent(invoiceNo)}/xml`, `${invoiceNo}-tt78.xml`, () => openLogin())}
          >
            Tải file .XML
          </button>
          <button type="button" className="btn teal sm" onClick={handleSendHilo}>
            Ký XAdES-BES & Đẩy Hilo CQT
          </button>
        </div>
      </div>
    </ModalBackdrop>
  );
};
