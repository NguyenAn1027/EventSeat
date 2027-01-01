\if :confirmed
SELECT 'order', count(*), count(*) FILTER (WHERE "Id" = :'order_id'::uuid
       AND "UserId" = (SELECT "Id" FROM "AspNetUsers" WHERE "Email" = :'winner_email')
       AND "Status" = 'Confirmed' AND "Total" = :'total'::numeric)
FROM "Orders" WHERE "HoldId" = :'hold'::uuid
UNION ALL
SELECT 'ticket', count(*), count(*) FILTER (WHERE "OrderId" = :'order_id'::uuid AND "HoldId" = :'hold'::uuid)
FROM "Tickets" WHERE "ShowtimeSeatId" = :'seat'::uuid
UNION ALL
SELECT 'sold_seat', count(*), count(*) FILTER (WHERE "ActiveHoldId" IS NULL)
FROM "ShowtimeSeats" WHERE "Id" = :'seat'::uuid
UNION ALL
SELECT 'confirm_key', count(*), count(*) FILTER (WHERE "ResultId" = :'order_id'::uuid
       AND "UserId" = (SELECT "Id" FROM "AspNetUsers" WHERE "Email" = :'winner_email'))
FROM "IdempotencyRecords" WHERE "Operation" = 'ConfirmHold' AND "Key" = :'confirm_key'::uuid
UNION ALL
SELECT 'duplicate_orders', count(*), 0
FROM (SELECT "HoldId" FROM "Orders" GROUP BY "HoldId" HAVING count(*) > 1) AS duplicates
UNION ALL
SELECT 'duplicate_tickets', count(*), 0
FROM (SELECT "ShowtimeSeatId" FROM "Tickets" GROUP BY "ShowtimeSeatId" HAVING count(*) > 1) AS duplicates
UNION ALL
SELECT 'sold_with_pointer', count(*), 0
FROM "ShowtimeSeats" s JOIN "Tickets" t ON t."ShowtimeSeatId" = s."Id"
WHERE s."ActiveHoldId" IS NOT NULL;
\else
SELECT 'holds', count(*), count(*) FILTER (WHERE h."Id" = :'hold'::uuid
       AND h."UserId" = (SELECT "Id" FROM "AspNetUsers" WHERE "Email" = :'winner_email')
       AND h."ExpiresAt" > statement_timestamp()
       AND h."ExpiresAt" = LEAST(h."CreatedAt" + interval '10 minutes', s."SalesCloseAt"))
FROM "SeatHolds" h JOIN "Showtimes" s ON s."Id" = h."ShowtimeId" WHERE h."ShowtimeId" = :'show'::uuid
UNION ALL
SELECT 'pointer', count(*), count(*) FILTER (WHERE "Id" = :'seat'::uuid AND "ActiveHoldId" = :'hold'::uuid)
FROM "ShowtimeSeats" WHERE "ShowtimeId" = :'show'::uuid
UNION ALL
SELECT 'items', count(*), count(*) FILTER (WHERE "HoldId" = :'hold'::uuid
       AND "ShowtimeSeatId" = :'seat'::uuid AND "PriceSnapshot" = :'total'::numeric)
FROM "HoldItems" WHERE "ShowtimeId" = :'show'::uuid
UNION ALL
SELECT 'hold_key', count(*), count(*) FILTER (WHERE "Key" = :'winner_key'::uuid AND "ResultId" = :'hold'::uuid
       AND "UserId" = (SELECT "Id" FROM "AspNetUsers" WHERE "Email" = :'winner_email'))
FROM "IdempotencyRecords" WHERE "Operation" = 'CreateHold' AND "Key" = ANY(:'keys'::uuid[]);
\endif
