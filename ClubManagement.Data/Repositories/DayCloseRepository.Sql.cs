namespace ClubManagement.Data.Repositories;

// The SOROL journal queries, copied from legacy ShopMenuApi SorolDataRepositories (the live, uncommented ones),
// with only the date literal ('" + date.ToShortDateString() + @"') replaced by @Date. Keep them in step with legacy.
public partial class DayCloseRepository
{
    // ---- verbatim from legacy SorolDataRepositories (date literal -> @Date) ----
    private const string SelectPurchaseByDateSql = """
WITH PurchaseSummary AS
                (
                    SELECT
                        rw.SupplierID,
                        sup.SupplierName AS ActName,
                        CAST(rw.EntryDate AS DATE) AS SaleDate,
                        SUM(rw.TotalAmt) AS TotalAmount,
                        CAST(
                            s.OtherAccountsPayableCode + FORMAT(rw.SupplierID, '0000')
                            AS NVARCHAR(10)
                        ) AS ActCodeCr,
                        s.FoodInventoryCode AS ActCodeDr,
                        CAST(rw.EntryDate AS DATE) AS EntryDate,

                        -- 🔥 Aggregate ChallanNo using STUFF
                        STUFF
                        (
                            (
                                SELECT ', ' + rw2.ChallanNo
                                FROM RawMaterialReceivingSummary rw2
                                WHERE rw2.SupplierID = rw.SupplierID
                                  AND CAST(rw2.EntryDate AS DATE) = CAST(rw.EntryDate AS DATE)
                                FOR XML PATH(''), TYPE
                            ).value('.', 'NVARCHAR(MAX)')
                        ,1,2,'') AS ChallanNo

                    FROM RawMaterialReceivingSummary rw
                    LEFT JOIN Supplier sup
                        ON sup.SupplierID = rw.SupplierID
                    CROSS JOIN SorolAccounts s
                    WHERE CAST(rw.EntryDate AS DATE) = @Date
                    GROUP BY
                        rw.SupplierID,
                        CAST(rw.EntryDate AS DATE),
                        s.FoodInventoryCode,
                        s.OtherAccountsPayableCode,
                        sup.SupplierName
                )

                SELECT *
                FROM
                (
                    -- =========================
                    -- Debit (Purchase)
                    -- =========================
                    SELECT
                        SupplierID,
                        'Purchase' AS ActName,
                        SaleDate,
                        ActCodeDr AS ActCode,
                        'DR' AS DrCr,
                        SUM(TotalAmount) AS ActAmount,
                        'The Purchase Amount Against For ' + ChallanNo +
                        ' And Dated:' + CONVERT(NVARCHAR(100), EntryDate) AS ActDescript
                    FROM PurchaseSummary
                    GROUP BY
                        SupplierID,
                        SaleDate,
                        ActCodeDr,
                        ChallanNo,
                        EntryDate

                    UNION ALL

                    -- =========================
                    -- Credit (VAT / Payable)
                    -- =========================
                    SELECT
                        SupplierID,
                        ActName,
                        SaleDate,
                        ActCodeCr AS ActCode,
                        'CR' AS DrCr,
                        SUM(TotalAmount) AS ActAmount,
                        'The VAT Against For ' + ChallanNo +
                        ' And Dated:' + CONVERT(NVARCHAR(100), EntryDate) AS ActDescript
                    FROM PurchaseSummary
                    GROUP BY
                        SupplierID,
                        ActName,
                        SaleDate,
                        ActCodeCr,
                        ChallanNo,
                        EntryDate
                ) q
                ORDER BY SupplierID, SaleDate;

""";

    private const string SelectPurchaseReturnByDateSql = """
WITH PurchaseReturnSummary AS
                            (
                                SELECT
                                    rw.SupId,
                                    sup.SupplierName AS ActName,
                                    CAST(rw.PostedDate AS DATE) AS SaleDate,

                                    -- business amount logic unchanged
                                    SUM(rw.ReturnStockCPU * (rw.ReturnQty / r.ConversionRate)) AS TotalAmount,

                                    CAST(
                                        s.OtherAccountsPayableCode + FORMAT(rw.SupId, '0000')
                                        AS NVARCHAR(10)
                                    ) AS ActCodeCr,

                                    s.FoodInventoryCode AS ActCodeDr,
                                    CAST(rw.EntryDate AS DATE) AS EntryDate,

                                    -- 🔥 Aggregate ReturnChallanNo using STUFF
                                    STUFF
                                    (
                                        (
                                            SELECT ', ' + rw2.ReturnChallanNo
                                            FROM RawMaterialReturn rw2
                                            WHERE rw2.SupId = rw.SupId
                                              AND CAST(rw2.EntryDate AS DATE) = CAST(rw.EntryDate AS DATE)
                                            FOR XML PATH(''), TYPE
                                        ).value('.', 'NVARCHAR(MAX)')
                                    ,1,2,'') AS ReturnChallanNo

                                FROM RawMaterialReturn rw
                                INNER JOIN RawMeterial r
                                    ON rw.RawMeterialID = r.ID
                                LEFT JOIN Supplier sup
                                    ON sup.SupplierID = rw.SupId
                                CROSS JOIN SorolAccounts s
                                WHERE CAST(rw.EntryDate AS DATE) = CAST(@Date AS DATE)
                               -- WHERE CAST(rw.EntryDate AS DATE) = CAST('8-18-2024' AS DATE)
                                GROUP BY
                                    rw.SupId,
                                    CAST(rw.PostedDate AS DATE),
                                    s.FoodInventoryCode,
                                    s.OtherAccountsPayableCode,
                                    sup.SupplierName,
                                    CAST(rw.EntryDate AS DATE)
                            )

                            SELECT *
                            FROM
                            (
                                -- =========================
                                -- Debit / Credit logic (unchanged)
                                -- =========================

                                -- Purchase Return (CR)
                                SELECT
                                    SupId AS SupplierID,
                                    'Purchase Return' AS ActName,
                                    SaleDate,
                                    ActCodeDr AS ActCode,
                                    'CR' AS DrCr,
                                    SUM(TotalAmount) AS ActAmount,
                                    'The Purchase Return Amount Against For ' + ReturnChallanNo +
                                    ' And Dated:' + CONVERT(NVARCHAR(100), EntryDate) AS ActDescript
                                FROM PurchaseReturnSummary
                                GROUP BY
                                    SupId,
                                    SaleDate,
                                    ActCodeDr,
                                    ReturnChallanNo,
                                    EntryDate

                                UNION ALL

                                -- VAT / Payable reversal (DR)
                                SELECT
                                    SupId AS SupplierID,
                                    ActName,
                                    SaleDate,
                                    ActCodeCr AS ActCode,
                                    'DR' AS DrCr,
                                    SUM(TotalAmount) AS ActAmount,
                                    'The VAT Amount Against For ' + ReturnChallanNo +
                                    ' And Dated:' + CONVERT(NVARCHAR(100), EntryDate) AS ActDescript
                                FROM PurchaseReturnSummary
                                GROUP BY
                                    SupId,
                                    ActName,
                                    SaleDate,
                                    ActCodeCr,
                                    ReturnChallanNo,
                                    EntryDate
                            ) q
                            ORDER BY SupplierID, SaleDate;

""";

    private const string SelectDamageByDateSql = """
WITH DamageSummary AS (
		                        SELECT rw.SupId,sup.SupplierName AS ActName,CAST(PostedDate AS DATE) AS SaleDate,
                                SUM(rw.ReturnStockCPU * (DamgeQty/r.ConversionRate)) AS TotalAmount,
                                CAST(s.DamageCode + FORMAT(rw.SupId, '0000') AS NVARCHAR(10)) AS ActCodeCr,
                                s.FoodInventoryCode AS ActCodeDr,cast( rw.EntryDate as date) EntryDate
                                FROM RawMaterialDML rw
                                INNER JOIN RawMeterial r ON rw.RawMeterialID = r.ID
								LEFT JOIN Supplier sup ON sup.SupplierID = rw.SupId
                                 CROSS JOIN SorolAccounts s
                               WHERE CAST(EntryDate AS DATE) = @Date
                                --WHERE CAST(EntryDate AS DATE) = CAST('7-10-2024' AS DATE)
                                GROUP BY rw.SupId, PostedDate,
                                         s.FoodInventoryCode, s.DamageCode,sup.SupplierName , cast( rw.EntryDate as date)
                            )
                             --Debit (Receivable)
                            select * from (
                                SELECT
                                   SupId AS SupplierID,'Damage' AS ActName,
                                    SaleDate,ActCodeDr AS ActCode,'CR' AS DrCr,SUM(TotalAmount) AS ActAmount, ('The Damage  Amount Against For  Dated:'+convert(nvarchar(100), EntryDate)) AS ActDescript
	                                FROM DamageSummary group by
                                    SaleDate,ActCodeDr,SupId,EntryDate UNION ALL
					            -- Credit (Purchase)
                                SELECT
                                    SupId AS SupplierID, ActName,SaleDate,
                                    ActCodeCr AS ActCode,'DR' AS DrCr,SUM(TotalAmount) AS ActAmount,('The VAT  Amount Against For  Dated:'+convert(nvarchar(100), EntryDate)) AS ActDescript
	                                FROM DamageSummary group by ActName,ActCodeCr,SaleDate,SupId     ,EntryDate
	                            ) as q  ORDER BY SupplierID, SaleDate;
""";

    private const string SelectCOGSByDateSql = """
WITH item_c AS
                    (
                    SELECT s.Item_id,s.PrvCusID, s.Invoice,s.RPU RPU, COUNT(1) i_c FROM dbo.Sale s WHERE CAST(s.SaleDT AS DATE) =@Date GROUP BY s.Item_id, s.Invoice,s.RPU,s.PrvCusID
                    ),
                    i_sal AS
                    (
                    SELECT  Invoice,a.PrvCusID, Item_id, Department, SUM( SQty)SQty, SUM(rQty)rQty,OptionsID,  AddonsID, MAX(RPU) RPU FROM (
                    SELECT Invoice,s.PrvCusID, Item_id, Department,  SQty,s.rQty, OptionsID, AddonsID,s.RPU FROM dbo.Sale s WHERE s.Item_id+s.Invoice+CONVERT(NVARCHAR(50), s.RPU) IN (SELECT item_c.Item_id+item_c.Invoice+CONVERT(NVARCHAR(50),item_c.RPU) FROM item_c WHERE i_c=1)
                    UNION
                    SELECT Invoice,s.PrvCusID, Item_id, Department, SUM(SQty) SQty,SUM(s.rQty) rQty, OptionsID, AddonsID,RPU RPU FROM dbo.Sale s WHERE s.Item_id+s.Invoice+CONVERT(NVARCHAR(50), s.RPU) IN (SELECT item_c.Item_id+item_c.Invoice+CONVERT(NVARCHAR(50),item_c.RPU)FROM item_c WHERE i_c>1)
                    AND OptionsID <> ''
                    GROUP BY Invoice,s.PrvCusID, Item_id, Department, OptionsID, AddonsID,s.RPU
                    ) a GROUP BY  Invoice,a.PrvCusID, Item_id, Department,  AddonsID,OptionsID
                    ),
                    sales AS
                    (
                    SELECT DISTINCT sr.Invoice,sr.SaleDT,sr.RawMaterialId,r.Name RawMaterialName,g.GroupName,u2.UnitName,
                    (SELECT
                    CASE WHEN (sr.OptionsID='' AND sr.AddonsID='')
                    THEN (SELECT Item_name FROM dbo.Items WHERE Items.Item_id=sr.Item_id)
                    WHEN (sr.OptionsID<>'' AND sr.AddonsID ='')
                    THEN (SELECT '- '+OptionsName
                    FROM dbo.Options

                    WHERE Options.OptionsID=sr.OptionsID)
                    WHEN (sr.AddonsID<>'' AND sr.OptionsID ='') THEN (SELECT '+ '+AddonsName FROM dbo.AddonsSetup WHERE AddonsSetup.AddonsID=sr.AddonsID)
                     END ) AS SaleItemName,
                    sr.RawMaterialSQty,sr.RawMaterialRQty,sr.OptionsID,sr.AddonsID
                    ,((sr.RawMaterialCPU/sr.RawMaterialSQty)*(sr.RawMaterialSQty-sr.RawMaterialRQty)) RawMaterialCPU ,(i_sal.SQty-i_sal.rQty) SaleQty,i_sal.RPU SaleItemPrice,
                    CASE WHEN (sr.OptionsID='' AND sr.AddonsID='') THEN 'Item'
                    WHEN (sr.OptionsID<>'') THEN 'Option'
                    WHEN (sr.AddonsID<>'') THEN 'Addons' END  AS SaleItemGroup,
                    ROW_NUMBER() OVER (PARTITION BY sr.Invoice,sr.Item_id,sr.OptionsID ORDER BY sr.RawMaterialId) AS RowNum

                    FROM dbo.SaleRawMaterial sr
                    inner JOIN rawmeterial r ON r.ID = sr.RawMaterialId
                    inner JOIN dbo.RawMeterialGroup g ON g.GroupID = r.GroupID
                    inner JOIN dbo.UnitType u2 ON u2.ID = r.ReceipeUnitTypeId
                    inner JOIN i_sal ON i_sal.Invoice = sr.Invoice AND i_sal.Item_id = sr.Item_id AND sr.Department = i_sal.Department AND sr.OptionsID = i_sal.OptionsID

                    WHERE CAST(sr.SaleDT AS DATE) =@Date
                     AND i_sal.RPU > 0 AND i_sal.SQty > 0
                     ),
                     production
                     AS
                     (
                      SELECT Invoice,SaleDT,RawMaterialId,r.Name,g.GroupName,u.UnitName,i.Item_name,SUM(s.RawMaterialSQty) RawMaterialSQty,0 RawMaterialRQty,'' OptionsId,'' AddonsId,
                    SUM(s.RawMaterialCPU) RawMaterialCPU, MAX(s.ItemSQty) ItemSQty,MAX(i.Item_RegularPrice) AS RPU,

                    ROW_NUMBER() OVER (PARTITION BY s.Invoice,s.Item_id ORDER BY s.RawMaterialId) AS RowNum,
                    'PreProduction' SaleItemGroup
                    FROM dbo.SaleRawMaterialPreProduction s
                    INNER JOIN items i ON i.Item_id = s.Item_id
                    INNER JOIN dbo.RawMeterial r ON r.ID = s.RawMaterialId
                    INNER JOIN dbo.RawMeterialGroup g ON r.GroupID = g.GroupID
                    INNER JOIN dbo.UnitType u ON u.ID = r.ReceipeUnitTypeId

                    WHERE CAST(s.SaleDT AS DATE) =@Date
                     GROUP BY
                     Invoice,SaleDT,RawMaterialId,r.Name,g.GroupName,u.UnitName,i.Item_name,s.Item_id
                     ),

                      cusmaping AS (
                                SELECT mc.PrvCusID, mc.PrvCusID mappedid FROM dbo.Customer mc WHERE mc.IsMasterMember=1
                                UNION ALL
                                SELECT sc.PrvCusID, mc.PrvCusID mappedid FROM dbo.Customer mc INNER JOIN dbo.Customer sc ON mc.MembershipNo=sc.MembershipNo AND mc.IsMasterMember=1 AND sc.IsMasterMember=0
                                )
                                         SELECT --c.PrvCusID , --ISNULL(c.QBCusName,'') CusName,
                                               'Cost Of Goods Sold' AS ActName, sr.COGSCode AS ActCodeDr,  sr.FoodInventoryCode AS ActCodeCr,'COGS Amount' AS ActDescript, SUM(k.Costs) ActAmount FROM (
                                         SELECT sales.Invoice,
                                                (sales.RawMaterialCPU/sales.RawMaterialSQty) * (sales.RawMaterialSQty- sales.RawMaterialRQty) Costs
                                                 FROM sales
                                        UNION ALL
                                        SELECT production.Invoice,
                                                    (production.RawMaterialCPU/production.RawMaterialSQty) * (production.RawMaterialSQty - production.RawMaterialRQty) Costs
                                                   FROM production
                                        ) k

                                        INNER JOIN dbo.SSummary s ON s.Invoice = k.Invoice
                         INNER JOIN cusmaping mcc ON s.PrvCusID=mcc.PrvCusID
                    INNER JOIN dbo.Customer c  ON c.PrvCusID = mcc.mappedid     --GROUP BY c.PrvCusID --c.QBCusName
                    CROSS JOIN SorolAccounts sr GROUP BY sr.COGSCode,sr.FoodInventoryCode
""";

    private const string SelectInventoryWriteOnByDateSql = """
WITH  InventoryAdjustmentOn  AS (
		                        SELECT  rw.StockReconcilationID ,'Inventory Adjustment (write on)' AS ActName,CAST(CreateDate AS DATE) AS SaleDate,
                                SUM(rw.ImbalanceQty * ReceipeCPU) AS TotalAmount,
								s.InventoryAdjustmentCode AS ActCodeCr,
                                s.FoodInventoryCode AS ActCodeDr
                                FROM RawMaterialStockReconsilation rw
                                 CROSS JOIN SorolAccounts s
                                 WHERE CAST(CreateDate AS DATE) = @Date  AND ImbalanceQty > 0
                             --  WHERE CAST(CreateDate AS DATE) = ''  AND ImbalanceQty > 0
                                GROUP BY  rw.StockReconcilationID ,CreateDate,  s.InventoryAdjustmentCode, s.FoodInventoryCode
                            )
                            -- Debit (Receivable)
                            select ActName,SaleDate,ActCode,DrCr, SUM(ActAmount) AS ActAmount, ActDescript from (
                                SELECT
                                  StockReconcilationID ,'Inventory' AS ActName,
                                    SaleDate,ActCodeDr AS ActCode,'DR' AS DrCr,SUM(TotalAmount) AS ActAmount, ('The Inventory Adjustment  Amount Against For  And Dated:'+convert(nvarchar(100), SaleDate)) AS ActDescript
	                                FROM InventoryAdjustmentOn group by
                                    StockReconcilationID,SaleDate,ActCodeDr UNION ALL
					            -- Credit (Purchase)
                                SELECT
                                     StockReconcilationID,ActName,SaleDate,
                                    ActCodeCr AS ActCode,'CR' AS DrCr,SUM(TotalAmount) AS ActAmount,('The Inventory Adjustment   Amount Against For And Dated:'+convert(nvarchar(100), SaleDate)) AS ActDescript
	                                FROM InventoryAdjustmentOn group by StockReconcilationID,ActName,ActCodeCr,SaleDate
	                            ) as q  GROUP BY ActName,SaleDate,ActCode,DrCr, ActDescript;
""";

    private const string SelectInventoryWriteOffByDateSql = """
WITH  InventoryAdjustmentOff  AS (
		                        SELECT  rw.StockReconcilationID ,'Inventory Adjustment (write off)' AS ActName,CAST(CreateDate AS DATE) AS SaleDate,
                                ABS(SUM(rw.ImbalanceQty * ReceipeCPU)) AS TotalAmount,
								s.InventoryAdjustmentCode AS ActCodeDr,
                                s.FoodInventoryCode AS ActCodeCr
                                FROM RawMaterialStockReconsilation rw
                                 CROSS JOIN SorolAccounts s
                                WHERE CAST(CreateDate AS DATE) = @Date  AND ImbalanceQty < 0
                                GROUP BY  rw.StockReconcilationID ,CreateDate,  s.InventoryAdjustmentCode, s.FoodInventoryCode
                            )
                            -- Debit (Receivable)
                            select * from (
                                SELECT
                                  StockReconcilationID ,'Inventory Adjustment (write off)' AS ActName,
                                    SaleDate,ActCodeDr AS ActCode,'DR' AS DrCr,SUM(TotalAmount) AS ActAmount, ('The Inventory Adjustment  Amount Against For  And Dated:'+convert(nvarchar(100), SaleDate))  AS ActDescript
	                                FROM InventoryAdjustmentOff group by
                                    StockReconcilationID,SaleDate,ActCodeDr UNION ALL
					            -- Credit (Purchase)
                                SELECT
                                     StockReconcilationID, 'Inventory' AS ActName,SaleDate,
                                    ActCodeCr AS ActCode,'CR' AS DrCr,SUM(TotalAmount) AS ActAmount,('The Inventory Adjustment  Amount Against For  And Dated:'+convert(nvarchar(100), SaleDate)) AS ActDescript
	                                FROM InventoryAdjustmentOff group by StockReconcilationID,ActName,ActCodeCr,SaleDate
	                            ) as q  ORDER BY StockReconcilationID,SaleDate;
""";

    private const string SelectSubscriptionByDateSql = """
WITH SubscriptionSummary AS(SELECT v.MemberShipNo,c.SorolCustomerId,(c.QBCusName + ' (' + v.MembershipNo + ')') AS ActName,
                            SUM(v.PaymentAmount) TotalAmount,SUM(v.LateAmount) ServiceCharge,SUM(v.PaymentAmount+v.LateAmount) NetAmt,
                            CAST(s.OtherAccountReceivableCode + c.SorolCustomerId AS NVARCHAR(20)) AS ActCodeDr,
                                s.SubscriptionCode AS ActCodeCr,s.LateFeeCode,v.ActualPaymentDate as SaleDt,cast( v.ActualPaymentDate as date) ActualPaymentDate
                            FROM dbo.mem_SubscriptionPaymentTemp v
							LEFT JOIN Customer c ON v.MemberShipNo = c.MembershipNo
							CROSS JOIN SorolAccounts s
                            WHERE CAST(v.ActualPaymentDate AS date) = @Date AND
                            c.QBCusName IS NOT NULL AND c.IsMasterMember=1
                            GROUP BY v.MemberShipNo,c.QBCusName,c.SorolCustomerId,s.SubscriptionCode,
							s.OtherAccountReceivableCode, s.LateFeeCode, v.ActualPaymentDate)

							select q.SorolCustomerId,q.ActName,q.ActCode,q.DrCr,SUM(q.ActAmount) ActAmount, q.ActDescript from (
                                SELECT
                                   SorolCustomerId, ActName,
                                    ActCodeDr AS ActCode,'DR' AS DrCr,SUM(NetAmt) AS ActAmount, ('The Subscription Amount  Against For ' + MemberShipNo +' And Dated:'+convert(nvarchar(100), ActualPaymentDate)) AS ActDescript,SaleDt
	                                FROM SubscriptionSummary group by ActName,SaleDt,cast( ActualPaymentDate as date), MemberShipNo,
                                    ActCodeDr,SorolCustomerId UNION ALL
					            -- Credit (Booking)
                                SELECT
                                    SorolCustomerId,'Subscription' AS ActName,
                                    ActCodeCr AS ActCode,'CR' AS DrCr,SUM(TotalAmount) AS ActAmount,('The Subscription Fee Against For ' + MemberShipNo +' And Dated:'+convert(nvarchar(100), ActualPaymentDate)) AS ActDescript,SaleDt
	                                FROM SubscriptionSummary WHERE TotalAmount > 0 group by ActCodeCr,SorolCustomerId,SaleDt,cast( ActualPaymentDate as date), MemberShipNo
                                UNION ALL
                            -- Credit (VAT)
                            SELECT
                                    SorolCustomerId,'Subscription' AS ActName,
                                    LateFeeCode AS ActCode,'CR' AS DrCr,SUM(ServiceCharge) AS ActAmount,('The Late Fee Against For ' + MemberShipNo +' And Dated:'+convert(nvarchar(100), ActualPaymentDate)) AS ActDescript,SaleDt
	                                FROM SubscriptionSummary WHERE ServiceCharge > 0 group by LateFeeCode,SorolCustomerId,SaleDt,cast( ActualPaymentDate as date), MemberShipNo
	                            ) as q GROUP BY q.SorolCustomerId,q.ActName,q.ActCode,q.DrCr,q.ActDescript  ORDER BY SorolCustomerId ASC;
""";

    private const string SelectVenueBookingByDateSql = """

                          WITH VenueBookingSummary AS
                        (
                            SELECT
                                MAX(cc.MembershipNo) AS MembershipNo,
                                cc.SorolCustomerId,
                                MAX(cc.QBCusName + ' (' + cc.MembershipNo + ')') AS ActName,

                                SUM(ABS(c.Amount)) AS TotalAmount,
                                SUM(ABS(c.Amount)) - ISNULL(ROUND(SUM(ABS(c.Amount * b.VatPercent) / (100 + b.VatPercent)), 2), 0) AS NetAmt,
                                 --ISNULL(ROUND(SUM(ABS(c.Amount * b.VatPercent) / (100 + b.VatPercent)), 2), 0) AS VatAmount,
                                    b.VatAmount as VatAmount,

                                CAST(s.OtherAccountReceivableCode + cc.SorolCustomerId AS NVARCHAR(20)) AS ActCodeDr,
                                s.VenueChargeCode AS ActCodeCr,
                                s.VATCode AS ActCodeVAT,

                                c.Dates AS SaleDt,
                                b.BookedNo,
                                CAST(b.BookedDate AS DATE) AS BookedDate

                            FROM dbo.CustomerLedger c
                            INNER JOIN dbo.mem_VenueBooking b
                                ON b.BookedNo = c.ReferenceId
                            INNER JOIN dbo.Customer cc
                                ON cc.PrvCusID = c.PrvCusID
                            CROSS JOIN SorolAccounts s

                            WHERE
                                c.TransactionType = 'VENUEBOOKING'
                                AND c.RefundId IS NULL
                                --AND c.Dates = '8-28-2024' -- change date as needed
                                AND c.Dates= @Date
                            GROUP BY
                                cc.SorolCustomerId,
                                c.Dates,
                                b.BookedNo,
                                b.BookedDate,
                                s.OtherAccountReceivableCode,
                                s.VenueChargeCode,
                                s.VATCode, b.VatAmount
                        )

                        SELECT
                            SorolCustomerId,
                            ActName,
                            ActCode,
                            DrCr,
                            SUM(ActAmount) AS ActAmount,
                            STRING_AGG(CASE
                                WHEN LTRIM(RTRIM(ActCode)) = '220501' THEN 'The Booking Amount Against (VAT) For ' + BookedNo
                                ELSE 'The Booking Amount Against For ' + BookedNo
                            END, ',')
                            + ' And Dated:' + CONVERT(NVARCHAR(10), MAX(BookedDate), 120) AS ActDescript,
                            SaleDt
                        FROM
                        (
                            -- =====================
                            -- Debit (Receivable)
                            -- =====================
                            SELECT
                                SorolCustomerId,
                                ActName,
                                ActCodeDr AS ActCode,
                                'DR' AS DrCr,
                                TotalAmount AS ActAmount,
                                BookedNo,
                                BookedDate,
                                SaleDt
                            FROM VenueBookingSummary

                            UNION ALL

                            -- =====================
                            -- Credit (Venue Booking)
                            -- =====================
                            SELECT
                                SorolCustomerId,
                                'Venue Booking' AS ActName,
                                ActCodeCr AS ActCode,
                                'CR' AS DrCr,
                                NetAmt AS ActAmount,
                                BookedNo,
                                BookedDate,
                                SaleDt
                            FROM VenueBookingSummary

                            UNION ALL

                            -- =====================
                            -- Credit (VAT)
                            -- =====================
                            SELECT
                                SorolCustomerId,
                                'Venue Booking' AS ActName,
                                ActCodeVAT AS ActCode,
                                'CR' AS DrCr,
                                VatAmount AS ActAmount,
                                BookedNo,
                                BookedDate,
                                SaleDt
                            FROM VenueBookingSummary
                            WHERE VatAmount > 0
                        ) x
                        GROUP BY
                            SorolCustomerId,
                            ActName,
                            ActCode,
                            DrCr,
                            SaleDt
                        ORDER BY SorolCustomerId, SaleDt DESC;


""";

    private const string SelectVenueBookingCancelByDateSql = """
WITH VenueBookingCancelSummary AS
                            (
                                SELECT
                                    MAX(cc.MembershipNo) AS MembershipNo,
                                    cc.SorolCustomerId,
                                    MAX(cc.QBCusName + ' (' + cc.MembershipNo + ')') AS ActName,

                                    SUM(ABS(c.Amount)) AS TotalAmount,
                                    SUM(ABS(c.Amount)) - ISNULL(ROUND(SUM(ABS(c.Amount * b.VatPercent) / (100 + b.VatPercent)), 2), 0) AS NetAmt,
                                    ISNULL(ROUND(SUM(ABS(c.Amount * b.VatPercent) / (100 + b.VatPercent)), 2), 0) AS VatAmount,

                                    CAST(s.OtherAccountReceivableCode + cc.SorolCustomerId AS NVARCHAR(20)) AS ActCodeCr,
                                    s.VenueChargeCode AS ActCodeDr,
                                    s.VATCode AS ActCodeVAT,

                                    c.Dates AS SaleDt,
                                    b.BookedNo,
                                    CAST(b.BookedDate AS DATE) AS BookedDate

                                FROM dbo.CustomerLedger c
                                INNER JOIN dbo.mem_VenueBooking b
                                    ON b.BookedNo = c.ReferenceId
                                INNER JOIN dbo.Customer cc
                                    ON cc.PrvCusID = c.PrvCusID
                                CROSS JOIN SorolAccounts s

                                WHERE
                                    c.TransactionType = 'VENUEBOOKING'
                                    AND c.RefundId IS NOT NULL
                                    AND c.Amount <> 0
                                  --  AND c.Dates = '9-29-2024' -- change date as needed
                                  AND c.Dates= @Date
                                GROUP BY
                                    cc.SorolCustomerId,
                                    c.Dates,
                                    b.BookedNo,
                                    b.BookedDate,
                                    s.OtherAccountReceivableCode,
                                    s.VenueChargeCode,
                                    s.VATCode
                            )

                            SELECT
                                SorolCustomerId,
                                ActName,
                                ActCode,
                                DrCr,
                                SUM(ActAmount) AS ActAmount,
                                -- Conditional ActDescript
                                CASE
                                    WHEN LTRIM(RTRIM(ActCode)) = '220501' THEN
                                        'The Booking Cancel (VAT) Amount Against For ' + STRING_AGG(BookedNo, ',') + ' And Dated:' + CONVERT(NVARCHAR(10), MAX(BookedDate), 120)
                                    ELSE
                                        'The Booking Cancel Amount Against For ' + STRING_AGG(BookedNo, ',') + ' And Dated:' + CONVERT(NVARCHAR(10), MAX(BookedDate), 120)
                                END AS ActDescript,
                                SaleDt
                            FROM
                            (
                                -- =====================
                                -- Debit / Credit depending on your mapping
                                -- =====================
                                -- Cancel Receivable (CR)
                                SELECT
                                    SorolCustomerId,
                                    ActName,
                                    ActCodeCr AS ActCode,
                                    'CR' AS DrCr,
                                    TotalAmount AS ActAmount,
                                    BookedNo,
                                    BookedDate,
                                    SaleDt
                                FROM VenueBookingCancelSummary

                                UNION ALL

                                -- Cancel Booking (DR)
                                SELECT
                                    SorolCustomerId,
                                    'Venue Booking' AS ActName,
                                    ActCodeDr AS ActCode,
                                    'DR' AS DrCr,
                                    NetAmt AS ActAmount,
                                    BookedNo,
                                    BookedDate,
                                    SaleDt
                                FROM VenueBookingCancelSummary

                                UNION ALL

                                -- Cancel VAT (DR)
                                SELECT
                                    SorolCustomerId,
                                    'Venue Booking' AS ActName,
                                    ActCodeVAT AS ActCode,
                                    'DR' AS DrCr,
                                    VatAmount AS ActAmount,
                                    BookedNo,
                                    BookedDate,
                                    SaleDt
                                FROM VenueBookingCancelSummary
                                WHERE VatAmount > 0
                            ) x
                            GROUP BY
                                SorolCustomerId,
                                ActName,
                                ActCode,
                                DrCr,
                                SaleDt
                            ORDER BY SorolCustomerId, SaleDt DESC;

""";

    private const string SelectServiceBookingByDateSql = """
WITH ServicebookingSummary AS (
                            SELECT
                                cc.MembershipNo,
                                cc.SorolCustomerId,
                                (cc.QBCusName + ' (' + cc.MembershipNo + ')') AS ActName,
                                SUM(ABS(c.Amount)) TotalAmount,
                                SUM(b.VatAmount) VatAmount,
                                SUM(b.ServiceChargeAmount) ServiceAmount,
                                SUM((ABS(c.Amount) - b.VatAmount - b.ServiceChargeAmount)) NetAmt,
                                CAST(s.OtherAccountReceivableCode + cc.SorolCustomerId AS NVARCHAR(20)) AS ActCodeDr,
                                s.ServiceSaleCode AS ActCodeCr,
                                s.VATCode,
                                s.ServiceChargeCode,
                                c.Dates AS SaleDate,
                                c.ReferenceId AS ServiceId -- Added to get individual Service Nos
                            FROM dbo.CustomerLedger c
                            INNER JOIN dbo.mem_ServiceSale b ON b.InvoiceNo = c.ReferenceId
                            INNER JOIN dbo.Customer cc ON cc.PrvCusID = c.PrvCusID
                            CROSS JOIN SorolAccounts s
                            WHERE c.TransactionType ='SERVICE' AND c.RefundId IS NULL
                             AND c.Dates=@Date
                            --AND c.Dates = '4-19-2025' -- Keep your date filter here
                            GROUP BY
                                cc.MembershipNo,
                                cc.QBCusName,
                                cc.SorolCustomerId,
                                s.OtherAccountReceivableCode,
                                s.VATCode,
                                s.ServiceSaleCode,
                                s.ServiceChargeCode,
                                c.Dates,
                                c.ReferenceId -- Group by the individual ID to keep it for aggregation
                        )
                        SELECT
                            SorolCustomerId,
                            ActName,
                            SaleDate,
                            ActCode,
                            DrCr,
                            SUM(ActAmount) AS ActAmount,
                            -- Constructing the dynamic ActDescript
                            CASE
                                -- If the ActCode matches the VATCode, use the (VAT) description
                                WHEN LTRIM(RTRIM(ActCode)) = LTRIM(RTRIM(MAX(VATCode))) THEN
                                    'The Service Booking (VAT) Amount Against For ' + STRING_AGG(ServiceId, ',') + ' And Dated:' + CONVERT(NVARCHAR(10), MAX(SaleDate), 120)
                                ELSE
                                    'The Service Booking Amount Against For ' + STRING_AGG(ServiceId, ',') + ' And Dated:' + CONVERT(NVARCHAR(10), MAX(SaleDate), 120)
                            END AS ActDescript
                        FROM (
                            -- Debit (Receivable)
                            SELECT
                                SorolCustomerId,
                                ActName,
                                SaleDate,
                                ActCodeDr AS ActCode,
                                'DR' AS DrCr,
                                TotalAmount AS ActAmount,
                                ServiceId,
                                VATCode -- Pass VATCode to use in outer comparison
                            FROM ServicebookingSummary

                            UNION ALL

                            -- Credit (Booking)
                            SELECT
                                SorolCustomerId,
                                'Service Booking' AS ActName,
                                SaleDate,
                                ActCodeCr AS ActCode,
                                'CR' AS DrCr,
                                NetAmt AS ActAmount,
                                ServiceId,
                                VATCode
                            FROM ServicebookingSummary

                            UNION ALL

                            -- Credit (VAT)
                            SELECT
                                SorolCustomerId,
                                'Service Booking' AS ActName,
                                SaleDate,
                                VATCode AS ActCode,
                                'CR' AS DrCr,
                                VatAmount AS ActAmount,
                                ServiceId,
                                VATCode
                            FROM ServicebookingSummary
                            WHERE VatAmount > 0

                            UNION ALL

                            -- Credit (Service Charge)
                            SELECT
                                SorolCustomerId,
                                'Service Booking' AS ActName,
                                SaleDate,
                                ServiceChargeCode AS ActCode,
                                'CR' AS DrCr,
                                ServiceAmount AS ActAmount,
                                ServiceId,
                                VATCode
                            FROM ServicebookingSummary
                            WHERE ServiceAmount > 0
                        ) q
                        GROUP BY SorolCustomerId, ActName, SaleDate, ActCode, DrCr
                        ORDER BY SorolCustomerId, SaleDate;
""";

    private const string SelectServiceBookingCancelByDateSql = """
WITH ServicebookingCancelSummary AS (
                            SELECT
                                cc.MembershipNo,
                                cc.SorolCustomerId,
                                (cc.QBCusName + ' (' + cc.MembershipNo + ')') AS ActName,
                                SUM(ABS(c.Amount)) TotalAmount,
                                SUM(b.VatAmount) VatAmount,
                                SUM(b.ServiceChargeAmount) ServiceAmount,
                                SUM((ABS(c.Amount) - b.VatAmount - b.ServiceChargeAmount)) NetAmt,
                                CAST(s.OtherAccountReceivableCode + cc.SorolCustomerId AS NVARCHAR(20)) AS ActCodeCr,
                                s.ServiceSaleCode AS ActCodeDr,
                                s.VATCode,
                                s.ServiceChargeCode,
                                c.Dates AS SaleDate,
                                CAST(c.Dates AS date) Dates,
                                c.ReferenceId AS ServiceId -- Added to track individual service numbers
                            FROM dbo.CustomerLedger c
                            INNER JOIN dbo.mem_ServiceSale b ON b.InvoiceNo = c.ReferenceId
                            INNER JOIN dbo.Customer cc ON cc.PrvCusID = c.PrvCusID
                            CROSS JOIN SorolAccounts s
                            WHERE c.TransactionType ='SERVICE' AND c.RefundId IS NOT NULL
                            AND c.Dates=@Date
                          -- AND c.Dates = '6-20-2025'
                            AND ABS(c.Amount) > 0
                            GROUP BY
                                cc.MembershipNo,
                                cc.QBCusName,
                                cc.SorolCustomerId,
                                s.OtherAccountReceivableCode,
                                s.VATCode,
                                s.ServiceSaleCode,
                                s.ServiceChargeCode,
                                c.Dates,
                                c.ReferenceId -- Added to Group By
                        )
                        SELECT
                            SorolCustomerId,
                            ActName,
                            SaleDate,
                            ActCode,
                            DrCr,
                            SUM(ActAmount) AS ActAmount,
                            -- Generate dynamic description with ServiceNos and Date
                            CASE
                                WHEN LTRIM(RTRIM(ActCode)) = LTRIM(RTRIM(MAX(VATCode))) THEN
                                    'The Service Booking (VAT) Amount Against For ' + STRING_AGG(ServiceId, ',') + ' And Dated:' + CONVERT(NVARCHAR(10), MAX(SaleDate), 120)
                                WHEN LTRIM(RTRIM(ActCode)) = LTRIM(RTRIM(MAX(ServiceChargeCode))) THEN
                                    'The Service Amount Against For ' + STRING_AGG(ServiceId, ',') + ' And Dated:' + CONVERT(NVARCHAR(10), MAX(SaleDate), 120)
                                ELSE
                                    'The Service Booking Amount Against For ' + STRING_AGG(ServiceId, ',') + ' And Dated:' + CONVERT(NVARCHAR(10), MAX(SaleDate), 120)
                            END AS ActDescript
                        FROM (
                            -- Credit (Receivable)
                            SELECT
                                SorolCustomerId,
                                ActName,
                                SaleDate,
                                ActCodeCr AS ActCode,
                                'CR' AS DrCr,
                                TotalAmount AS ActAmount,
                                ServiceId,
                                VATCode,
                                ServiceChargeCode
                            FROM ServicebookingCancelSummary

                            UNION ALL

                            -- Debit (Booking Refund)
                            SELECT
                                SorolCustomerId,
                                'Service Booking (Refund)' AS ActName,
                                SaleDate,
                                ActCodeDr AS ActCode,
                                'DR' AS DrCr,
                                NetAmt AS ActAmount,
                                ServiceId,
                                VATCode,
                                ServiceChargeCode
                            FROM ServicebookingCancelSummary

                            UNION ALL

                            -- Debit (VAT)
                            SELECT
                                SorolCustomerId,
                                'Service Booking (Refund)' AS ActName,
                                SaleDate,
                                VATCode AS ActCode,
                                'DR' AS DrCr,
                                VatAmount AS ActAmount,
                                ServiceId,
                                VATCode,
                                ServiceChargeCode
                            FROM ServicebookingCancelSummary
                            WHERE VatAmount > 0

                            UNION ALL

                            -- Debit (Service Charge)
                            SELECT
                                SorolCustomerId,
                                'Service Booking (Refund)' AS ActName,
                                SaleDate,
                                ServiceChargeCode AS ActCode,
                                'DR' AS DrCr,
                                ServiceAmount AS ActAmount,
                                ServiceId,
                                VATCode,
                                ServiceChargeCode
                            FROM ServicebookingCancelSummary
                            WHERE ServiceAmount > 0
                        ) q
                        GROUP BY SorolCustomerId, ActName, SaleDate, ActCode, DrCr
                        ORDER BY SorolCustomerId, SaleDate;
""";

    private const string SelectEventBookingByDateSql = """
WITH EventBookingSummary AS (
                                SELECT
                                    cc.MembershipNo,
                                    cc.SorolCustomerId,
                                    (cc.QBCusName + ' (' + cc.MembershipNo + ')') AS ActName,
                                    SUM(ABS(c.Amount)) TotalAmount,
                                    MAX(b.VatPercent) VatPercent,
                                    ROUND(SUM(ABS((c.Amount)*(b.VatPercent))/(100+(b.VatPercent))),2) VatAmount,
                                    SUM(ABS(c.Amount)) - ROUND(SUM(ABS((c.Amount)*(b.VatPercent))/(100+(b.VatPercent))),2) NetAmt,
                                    CAST(s.OtherAccountReceivableCode + cc.SorolCustomerId AS NVARCHAR(20)) AS ActCodeDr,
                                    s.EventProgramCode AS ActCodeCr,
                                    s.VATCode,
                                    c.Dates AS SaleDt,
                                    c.ReferenceId AS EventId -- Added to track individual Event IDs
                                FROM dbo.CustomerLedger c
                                INNER JOIN dbo.mem_SaleEventTicket b ON b.InvoiceNo = c.ReferenceId
                                INNER JOIN dbo.Customer cc ON cc.PrvCusID = c.PrvCusID
                                CROSS JOIN SorolAccounts s
                                WHERE c.TransactionType ='EVENT' AND c.RefundId IS NULL AND ABS(c.Amount) > 0 AND c.Dates= @Date
                                --AND c.Dates = '10-22-2024'
                                GROUP BY
                                    cc.MembershipNo,
                                    cc.QBCusName,
                                    cc.SorolCustomerId,
                                    c.Dates,
                                    s.OtherAccountReceivableCode,
                                    s.VATCode,
                                    s.EventProgramCode,
                                    c.ReferenceId -- Group by EventId to include it in the result
                            )
                            SELECT
                                SorolCustomerId,
                                ActName,
                                SaleDt AS SaleDate,
                                ActCode,
                                DrCr,
                                SUM(ActAmount) AS ActAmount,
                                -- Generate dynamic description with EventIds and Date
                                CASE
                                    WHEN LTRIM(RTRIM(ActCode)) = LTRIM(RTRIM(MAX(VATCode))) THEN
                                        'The Event Booking (VAT) Amount Against For ' + STRING_AGG(EventId, ',') + ' And Dated:' + CONVERT(NVARCHAR(10), MAX(SaleDt), 120)
                                    ELSE
                                        'The Event Booking Amount Against For ' + STRING_AGG(EventId, ',') + ' And Dated:' + CONVERT(NVARCHAR(10), MAX(SaleDt), 120)
                                END AS ActDescript
                            FROM (
                                -- Debit (Receivable)
                                SELECT
                                    SorolCustomerId,
                                    ActName,
                                    SaleDt,
                                    ActCodeDr AS ActCode,
                                    'DR' AS DrCr,
                                    TotalAmount AS ActAmount,
                                    EventId,
                                    VATCode
                                FROM EventBookingSummary

                                UNION ALL

                                -- Credit (Booking)
                                SELECT
                                    SorolCustomerId,
                                    'Event Booking' AS ActName,
                                    SaleDt,
                                    ActCodeCr AS ActCode,
                                    'CR' AS DrCr,
                                    NetAmt AS ActAmount,
                                    EventId,
                                    VATCode
                                FROM EventBookingSummary

                                UNION ALL

                                -- Credit (VAT)
                                SELECT
                                    SorolCustomerId,
                                    'Event Booking' AS ActName,
                                    SaleDt,
                                    VATCode AS ActCode,
                                    'CR' AS DrCr,
                                    VatAmount AS ActAmount,
                                    EventId,
                                    VATCode
                                FROM EventBookingSummary
                                WHERE VatAmount > 0
                            ) q
                            GROUP BY SorolCustomerId, ActName, SaleDt, ActCode, DrCr
                            ORDER BY SorolCustomerId, SaleDt DESC;
""";

    private const string SelectEventBookingCancelByDateSql = """
WITH EventBookingCancelSummary AS (
                                SELECT
                                    cc.MembershipNo,
                                    cc.SorolCustomerId,
                                    (cc.QBCusName + ' (' + cc.MembershipNo + ')') AS ActName,
                                    SUM(ABS(c.Amount)) TotalAmount,
                                    MAX(b.VatPercent) VatPercent,
                                    ROUND(SUM(ABS((c.Amount)*(b.VatPercent))/(100+(b.VatPercent))),2) VatAmount,
                                    SUM(ABS(c.Amount)) - ROUND(SUM(ABS((c.Amount)*(b.VatPercent))/(100+(b.VatPercent))),2) NetAmt,
                                    CAST(s.OtherAccountReceivableCode + cc.SorolCustomerId AS NVARCHAR(20)) AS ActCodeCr,
                                    s.EventProgramCode AS ActCodeDr,
                                    s.VATCode,
                                    c.Dates AS SaleDt,
                                    c.ReferenceId AS EventId -- Added to track individual Event IDs
                                FROM dbo.CustomerLedger c
                                INNER JOIN dbo.mem_SaleEventTicket b ON b.InvoiceNo = c.ReferenceId
                                INNER JOIN dbo.Customer cc ON cc.PrvCusID = c.PrvCusID
                                CROSS JOIN SorolAccounts s
                                WHERE c.TransactionType ='EVENT' AND c.RefundId IS NOT NULL AND ABS(c.Amount) > 0  AND c.Dates= @Date
                                --AND c.Dates = '1-22-2024'
                                GROUP BY
                                    cc.MembershipNo,
                                    cc.QBCusName,
                                    cc.SorolCustomerId,
                                    c.Dates,
                                    s.OtherAccountReceivableCode,
                                    s.VATCode,
                                    s.EventProgramCode,
                                    c.ReferenceId -- Group by EventId to include it in the result
                            )
                            SELECT
                                SorolCustomerId,
                                ActName,
                                SaleDt AS SaleDate,
                                ActCode,
                                DrCr,
                                SUM(ActAmount) AS ActAmount,
                                -- Generate dynamic description with EventIds and Date
                                CASE
                                    WHEN LTRIM(RTRIM(ActCode)) = LTRIM(RTRIM(MAX(VATCode))) THEN
                                        'The Booking Cancel (VAT) Amount Against For ' + STRING_AGG(EventId, ',') + ' And Dated:' + CONVERT(NVARCHAR(10), MAX(SaleDt), 120)
                                    ELSE
                                        'The Booking Cancel Amount Against For ' + STRING_AGG(EventId, ',') + ' And Dated:' + CONVERT(NVARCHAR(10), MAX(SaleDt), 120)
                                END AS ActDescript
                            FROM (
                                -- Credit (Receivable)
                                SELECT
                                    SorolCustomerId,
                                    ActName,
                                    SaleDt,
                                    ActCodeCr AS ActCode,
                                    'CR' AS DrCr,
                                    TotalAmount AS ActAmount,
                                    EventId,
                                    VATCode
                                FROM EventBookingCancelSummary

                                UNION ALL

                                -- Debit (Booking Refund)
                                SELECT
                                    SorolCustomerId,
                                    'Event Booking' AS ActName,
                                    SaleDt,
                                    ActCodeDr AS ActCode,
                                    'DR' AS DrCr,
                                    NetAmt AS ActAmount,
                                    EventId,
                                    VATCode
                                FROM EventBookingCancelSummary

                                UNION ALL

                                -- Debit (VAT)
                                SELECT
                                    SorolCustomerId,
                                    'Event Booking' AS ActName,
                                    SaleDt,
                                    VATCode AS ActCode,
                                    'DR' AS DrCr,
                                    VatAmount AS ActAmount,
                                    EventId,
                                    VATCode
                                FROM EventBookingCancelSummary
                                WHERE VatAmount > 0
                            ) q
                            GROUP BY SorolCustomerId, ActName, SaleDt, ActCode, DrCr
                            ORDER BY SorolCustomerId, SaleDt DESC;
""";
}
