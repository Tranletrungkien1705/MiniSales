import React, { useEffect, useState } from 'react';
import { FileSpreadsheet, Printer, AlertTriangle } from 'lucide-react';
import { apiFetch, downloadBinary, fmtM, fmtMoney, fmtDT } from '../api/client';
import { useAuth } from '../context/AuthContext';
import { StatusBadge } from '../components/StatusBadge';

export const BiReportsPage: React.FC = () => {
  const { openLogin, showFlash } = useAuth();
  const [data, setData] = useState<any>(null);
  const [dealerFilter, setDealerFilter] = useState('');
  const [activeTab, setActiveTab] = useState<'dealer' | 'model' | 'rep' | 'ar' | 'discount' | 'allocation' | 'channel' | 'tax'>('dealer');
  const [loading, setLoading] = useState(true);

  const load = async (dealer = dealerFilter) => {
    setLoading(true);
    try {
      const qs = dealer ? `?dealer=${encodeURIComponent(dealer)}` : '';
      const r = await apiFetch(`/api/v1/reports/sales-bi${qs}`, {}, () => openLogin());
      setData(r);
    } catch (e: any) {
      showFlash(false, e.message);
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void load('');
  }, []);

  const summary = data?.summary;
  const funnel = data?.funnel;
  const stages: any[] = funnel?.stages || [];
  const maxStage = Math.max(1, ...stages.map((s) => s.count));

  return (
    <div>
      <div className="card" style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: 12 }}>
        <div>
          <h2 className="card-title">Báo cáo Quản trị Doanh thu &amp; Phân tích BI Đa chiều</h2>
          <div className="muted">Phễu chuyển đổi, Doanh thu &amp; Biên lợi nhuận gộp, Tuổi nợ AR và Kiểm soát Chiết khấu &gt;10%</div>
        </div>
        <div className="row">
          <input
            style={{ width: 150 }}
            placeholder="Lọc mã đại lý (VN001...)"
            value={dealerFilter}
            onChange={(e) => setDealerFilter(e.target.value)}
          />
          <button type="button" className="btn sm ghost" onClick={() => load(dealerFilter)}>Áp dụng</button>
          <button
            type="button"
            className="btn sm teal"
            onClick={() => downloadBinary(`/api/v1/export/sales-bi.xlsx${dealerFilter ? `?dealer=${encodeURIComponent(dealerFilter)}` : ''}`, 'minisales-bi-report.xlsx', () => openLogin())}
          >
            <FileSpreadsheet size={14} /> Xuất BI Excel (.xlsx)
          </button>
          <button
            type="button"
            className="btn sm"
            onClick={() => downloadBinary(`/api/v1/export/sales-bi.pdf${dealerFilter ? `?dealer=${encodeURIComponent(dealerFilter)}` : ''}`, 'minisales-bi-report.pdf', () => openLogin())}
          >
            <Printer size={14} /> In / Tải BI PDF
          </button>
        </div>
      </div>

      {loading || !summary ? (
        <div className="card muted">Đang tổng hợp báo cáo BI...</div>
      ) : (
        <>
          <div className="kpi-grid">
            <div className="kpi">
              <div className="kpi-label">Doanh thu thực nhận (Delivered/Closed)</div>
              <div className="kpi-val">{fmtM(summary.netRevenue)}</div>
              <div className="kpi-sub">{summary.deliveredCount} xe · AOV: {fmtM(summary.aov)}</div>
            </div>
            <div className="kpi">
              <div className="kpi-label">Giá trị đơn xác nhận (Booked)</div>
              <div className="kpi-val">{fmtM(summary.bookedRevenue)}</div>
              <div className="kpi-sub">{summary.totalOrders} hợp đồng hiệu lực</div>
            </div>
            <div className="kpi">
              <div className="kpi-label">Lãi gộp &amp; Biên lợi nhuận gộp</div>
              <div className="kpi-val">{fmtM(summary.grossProfit)}</div>
              <div className="kpi-sub">Gross Margin: <strong>{summary.grossMarginPercent}%</strong></div>
            </div>
            <div className="kpi">
              <div className="kpi-label">Tổng thu &amp; Phải thu (AR)</div>
              <div className="kpi-val">{fmtM(summary.totalDepositsCollected)}</div>
              <div className="kpi-sub">Còn phải thu: {fmtM(summary.totalOutstandingAr)}</div>
            </div>
            <div className="kpi">
              <div className="kpi-label">Cảnh báo CK &gt;10% chờ duyệt</div>
              <div className="kpi-val" style={{ color: summary.pendingApprovalDiscounts > 0 ? 'var(--warn)' : 'var(--ok)' }}>
                {summary.pendingApprovalDiscounts}
              </div>
              <div className="kpi-sub">Báo giá đang chờ GĐKD duyệt</div>
            </div>
          </div>

          <div className="grid-2">
            <div className="card">
              <div className="card-header">
                <h3 className="card-title">Phễu Chuyển đổi Lead-to-Cash</h3>
                <span className="muted">L2Q: {funnel.leadToQuoteRate}% · Q2O: {funnel.quoteToOrderRate}% · Win: {funnel.winRate}%</span>
              </div>
              <svg width="100%" height={stages.length * 34 + 10} viewBox={`0 0 540 ${stages.length * 34 + 10}`}>
                {stages.map((st, idx) => {
                  const w = Math.max(16, Math.round((st.count / maxStage) * 280));
                  const fill = st.stage === 'Lost' ? '#94a3b8' : st.stage === 'Converted' ? '#059669' : '#1d4ed8';
                  return (
                    <g key={st.stage} transform={`translate(0, ${idx * 34 + 6})`}>
                      <text x="0" y="16" fontSize="11.5" fill="#334155" fontWeight="600">{st.label}</text>
                      <rect x="175" y="4" width={w} height="18" rx="4" fill={fill} opacity="0.88" />
                      <text x={182 + w} y="16" fontSize="11" fill="#0f172a" fontWeight="700">
                        {st.count} ({st.conversionPercent}%)
                      </text>
                    </g>
                  );
                })}
              </svg>
            </div>

            <div className="card">
              <div className="card-header">
                <h3 className="card-title">Phân rã Tuổi nợ Phải thu (AR Aging)</h3>
                <span className="muted">Tổng AR: {fmtMoney(summary.totalOutstandingAr)}</span>
              </div>
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Nhóm tuổi nợ</th>
                      <th className="right">Số hợp đồng</th>
                      <th className="right">Dư nợ phải thu</th>
                    </tr>
                  </thead>
                  <tbody>
                    {(data.arBuckets || []).map((b: any) => (
                      <tr key={b.bucket}>
                        <td><strong>{b.bucket}</strong></td>
                        <td className="right tnum">{b.count}</td>
                        <td className="right tnum"><strong>{fmtMoney(b.amount)}</strong></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          </div>

          <div className="card">
            <div className="card-header">
              <div className="row">
                <button type="button" className={`btn sm ${activeTab === 'dealer' ? '' : 'ghost'}`} onClick={() => setActiveTab('dealer')}>Theo Đại lý / Kênh</button>
                <button type="button" className={`btn sm ${activeTab === 'model' ? '' : 'ghost'}`} onClick={() => setActiveTab('model')}>Theo Dòng xe</button>
                <button type="button" className={`btn sm ${activeTab === 'rep' ? '' : 'ghost'}`} onClick={() => setActiveTab('rep')}>Hiệu suất TVBH &amp; Hoa hồng</button>
                <button type="button" className={`btn sm ${activeTab === 'ar' ? '' : 'ghost'}`} onClick={() => setActiveTab('ar')}>Chi tiết Công nợ AR</button>
                <button type="button" className={`btn sm ${activeTab === 'discount' ? '' : 'ghost'}`} onClick={() => setActiveTab('discount')}>Kiểm soát Chiết khấu</button>
                <button type="button" className={`btn sm ${activeTab === 'allocation' ? '' : 'ghost'}`} onClick={() => setActiveTab('allocation')}>Phân bổ &amp; Tín dụng ĐL</button>
                <button type="button" className={`btn sm ${activeTab === 'channel' ? '' : 'ghost'}`} onClick={() => setActiveTab('channel')}>Omnichannel &amp; OTD</button>
                <button type="button" className={`btn sm ${activeTab === 'tax' ? '' : 'ghost'}`} onClick={() => setActiveTab('tax')}>Thuế TT78 &amp; Vay NH</button>
              </div>
            </div>

            {activeTab === 'dealer' && (
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Mã ĐL</th>
                      <th>Tên Đại lý / Kênh</th>
                      <th>Kênh</th>
                      <th className="right">Đơn</th>
                      <th className="right">Đã giao</th>
                      <th className="right">Doanh thu</th>
                      <th className="right">Giá vốn</th>
                      <th className="right">Lãi gộp</th>
                      <th className="right">Biên GP %</th>
                    </tr>
                  </thead>
                  <tbody>
                    {(data.byDealer || []).map((d: any) => (
                      <tr key={d.dealerCode}>
                        <td className="mono">{d.dealerCode}</td>
                        <td><strong>{d.dealerName}</strong></td>
                        <td><span className="badge primary">{d.channelType}</span></td>
                        <td className="right tnum">{d.ordersCount}</td>
                        <td className="right tnum">{d.deliveredCount}</td>
                        <td className="right tnum">{fmtMoney(d.netRevenue)}</td>
                        <td className="right tnum">{fmtMoney(d.costTotal)}</td>
                        <td className="right tnum" style={{ color: 'var(--ok)', fontWeight: 700 }}>{fmtMoney(d.grossProfit)}</td>
                        <td className="right tnum"><strong>{d.grossMarginPercent}%</strong></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}

            {activeTab === 'model' && (
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Dòng xe</th>
                      <th className="right">Số lượng</th>
                      <th className="right">Doanh thu</th>
                      <th className="right">% Giảm giá TB</th>
                      <th className="right">Lãi gộp</th>
                      <th className="right">Biên GP %</th>
                    </tr>
                  </thead>
                  <tbody>
                    {(data.byModel || []).map((m: any) => (
                      <tr key={m.model}>
                        <td><strong>{m.model}</strong></td>
                        <td className="right tnum">{m.unitsCount}</td>
                        <td className="right tnum">{fmtMoney(m.netRevenue)}</td>
                        <td className="right tnum">{m.avgDiscountPercent}%</td>
                        <td className="right tnum" style={{ color: 'var(--ok)', fontWeight: 700 }}>{fmtMoney(m.grossProfit)}</td>
                        <td className="right tnum"><strong>{m.grossMarginPercent}%</strong></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}

            {activeTab === 'rep' && (
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Mã NV</th>
                      <th>Họ tên TVBH</th>
                      <th>Đại lý</th>
                      <th>Chức danh / Bậc HH</th>
                      <th className="right">Xe bán</th>
                      <th className="right">Doanh thu</th>
                      <th className="right">% Đạt Quota</th>
                      <th className="right">Hoa hồng tạm tính</th>
                    </tr>
                  </thead>
                  <tbody>
                    {(data.bySalesRep || []).map((r: any) => (
                      <tr key={r.staffCode}>
                        <td className="mono">{r.staffCode}</td>
                        <td><strong>{r.fullName}</strong></td>
                        <td className="mono">{r.dealerCode}</td>
                        <td>{r.title} · <span className="badge info">{r.commissionTier}</span></td>
                        <td className="right tnum">{r.soldUnits} / {r.quotaUnits}</td>
                        <td className="right tnum">{fmtMoney(r.revenue)}</td>
                        <td className="right tnum"><strong>{r.quotaPercent}%</strong></td>
                        <td className="right tnum" style={{ color: 'var(--ok)', fontWeight: 700 }}>{fmtMoney(r.commissionAmount)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}

            {activeTab === 'ar' && (
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Mã HĐ</th>
                      <th>Khách hàng</th>
                      <th>Đại lý</th>
                      <th>Dòng xe</th>
                      <th className="right">Giá trị HĐ</th>
                      <th className="right">Đã thu</th>
                      <th className="right">Còn phải thu</th>
                      <th className="right">Tuổi nợ</th>
                      <th>Nhóm</th>
                      <th>Trạng thái</th>
                    </tr>
                  </thead>
                  <tbody>
                    {(data.arItems || []).map((a: any) => (
                      <tr key={a.orderCode}>
                        <td className="mono">{a.orderCode}</td>
                        <td><strong>{a.customerName}</strong><div className="muted">{a.phone}</div></td>
                        <td className="mono">{a.dealerCode}</td>
                        <td>{a.model}</td>
                        <td className="right tnum">{fmtMoney(a.netPrice)}</td>
                        <td className="right tnum">{fmtMoney(a.paid)}</td>
                        <td className="right tnum" style={{ color: 'var(--err)', fontWeight: 700 }}>{fmtMoney(a.outstanding)}</td>
                        <td className="right tnum">{a.agingDays} ngày</td>
                        <td><span className="badge warning">{a.bucket}</span></td>
                        <td><StatusBadge status={a.status} /></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}

            {activeTab === 'discount' && (
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Số Báo giá</th>
                      <th>Khách hàng</th>
                      <th>TVBH</th>
                      <th>Dòng xe</th>
                      <th className="right">Niêm yết</th>
                      <th className="right">Tổng giảm</th>
                      <th className="right">% CK</th>
                      <th>Trạng thái duyệt</th>
                      <th>Người duyệt / Lý do</th>
                      <th>Ngày tạo</th>
                    </tr>
                  </thead>
                  <tbody>
                    {(data.discountAuditItems || []).map((dc: any) => (
                      <tr key={dc.quoteNo}>
                        <td className="mono">{dc.quoteNo}</td>
                        <td><strong>{dc.customerName}</strong></td>
                        <td>{dc.salesConsultant || '—'}</td>
                        <td>{dc.model}</td>
                        <td className="right tnum">{fmtMoney(dc.listPrice)}</td>
                        <td className="right tnum">{fmtMoney(dc.totalDiscount)}</td>
                        <td className="right tnum">
                          <span className={`badge ${dc.discountPercent > 10 ? 'danger' : 'warning'}`}>
                            {dc.discountPercent > 10 && <AlertTriangle size={11} />} {dc.discountPercent}%
                          </span>
                        </td>
                        <td><StatusBadge status={dc.status} /></td>
                        <td className="muted">{dc.approvedBy || dc.rejectionReason || 'Chờ phê duyệt'}</td>
                        <td className="muted">{fmtDT(dc.createdAt)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}

            {activeTab === 'allocation' && (
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Mã ĐL</th>
                      <th>Đại lý</th>
                      <th className="right">Số đơn</th>
                      <th className="right">Đặt / Duyệt</th>
                      <th className="right">Fill Rate %</th>
                      <th className="right">Hạn mức TD</th>
                      <th className="right">Công nợ</th>
                      <th className="right">% Dùng HM</th>
                      <th className="right">CreditHold</th>
                    </tr>
                  </thead>
                  <tbody>
                    {(data.dealerAllocations || []).map((al: any) => (
                      <tr key={al.dealerCode}>
                        <td className="mono">{al.dealerCode}</td>
                        <td><strong>{al.dealerName}</strong></td>
                        <td className="right tnum">{al.ordersCount}</td>
                        <td className="right tnum">{al.requestedQty} / <strong>{al.approvedQty}</strong></td>
                        <td className="right tnum"><span className="badge info">{al.fillRatePercent}%</span></td>
                        <td className="right tnum">{fmtMoney(al.creditLimit)}</td>
                        <td className="right tnum">{fmtMoney(al.currentReceivable)}</td>
                        <td className="right tnum"><span className={`badge ${al.creditUtilPercent >= 85 ? 'danger' : 'success'}`}>{al.creditUtilPercent}%</span></td>
                        <td className="right tnum">{al.creditHoldCount}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}

            {activeTab === 'channel' && (
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Kênh Bán hàng</th>
                      <th className="right">Tổng đơn</th>
                      <th className="right">Đã giao</th>
                      <th className="right">Hoàn / Hủy</th>
                      <th className="right">GMV</th>
                      <th className="right">Phí sàn &amp; VC</th>
                      <th className="right">Net P&amp;L Kênh</th>
                      <th className="right">Tỷ lệ hoàn %</th>
                      <th className="right">OTD %</th>
                    </tr>
                  </thead>
                  <tbody>
                    {(data.channelLogistics || []).map((ch: any) => (
                      <tr key={ch.channel}>
                        <td><span className="badge primary">{ch.channel}</span></td>
                        <td className="right tnum">{ch.ordersCount}</td>
                        <td className="right tnum">{ch.deliveredCount}</td>
                        <td className="right tnum">{ch.returnedCount}</td>
                        <td className="right tnum">{fmtMoney(ch.gmv)}</td>
                        <td className="right tnum">{fmtMoney(ch.platformFees)}</td>
                        <td className="right tnum" style={{ color: 'var(--ok)', fontWeight: 700 }}>{fmtMoney(ch.netChannelPnl)}</td>
                        <td className="right tnum">{ch.returnRatePercent}%</td>
                        <td className="right tnum"><span className="badge success">{ch.otdRatePercent}%</span></td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}

            {activeTab === 'tax' && data.taxAudit && (
              <div style={{ display: 'grid', gap: 14 }}>
                <div className="kpi-grid">
                  <div className="kpi"><div className="kpi-label">Doanh thu VAT 8% (NQ giảm thuế)</div><div className="kpi-val">{fmtM(data.taxAudit.vat8Revenue)}</div></div>
                  <div className="kpi"><div className="kpi-label">Doanh thu VAT 10%</div><div className="kpi-val">{fmtM(data.taxAudit.vat10Revenue)}</div></div>
                  <div className="kpi"><div className="kpi-label">Tổng Thuế GTGT đã xuất</div><div className="kpi-val">{fmtM(data.taxAudit.totalVatCollected)}</div></div>
                  <div className="kpi"><div className="kpi-label">Đơn đã giao chưa xuất HĐĐT</div><div className="kpi-val" style={{ color: data.taxAudit.uninvoicedDeliveredCount > 0 ? 'var(--err)' : 'var(--ok)' }}>{data.taxAudit.uninvoicedDeliveredCount}</div></div>
                  <div className="kpi"><div className="kpi-label">Sai lệch đối soát HĐĐT</div><div className="kpi-val">{fmtM(data.taxAudit.reconcileDiff)}</div></div>
                </div>
                <div className="table-wrap">
                  <table>
                    <thead>
                      <tr>
                        <th>Mã Ngân hàng</th>
                        <th>Tên Ngân hàng</th>
                        <th className="right">Số Hồ sơ</th>
                        <th className="right">Tổng giá trị vay</th>
                        <th className="right">Đã cấp Bảo lãnh</th>
                        <th className="right">Đã giải ngân</th>
                        <th className="right">% Giải ngân</th>
                      </tr>
                    </thead>
                    <tbody>
                      {(data.bankLoanPipeline || []).map((b: any) => (
                        <tr key={b.bankCode}>
                          <td className="mono">{b.bankCode}</td>
                          <td><strong>{b.bankName}</strong></td>
                          <td className="right tnum">{b.loansCount}</td>
                          <td className="right tnum">{fmtMoney(b.totalLoanAmount)}</td>
                          <td className="right tnum">{b.guaranteeIssuedCount}</td>
                          <td className="right tnum">{b.disbursedCount}</td>
                          <td className="right tnum"><span className="badge success">{b.disbursementRatePercent}%</span></td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              </div>
            )}
          </div>
        </>
      )}
    </div>
  );
};
