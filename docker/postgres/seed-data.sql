-- Sample data for all service databases, so a fresh install is not empty.
-- Run it AFTER the services have started once (their migrations create the tables) and only on EMPTY tables:
--   Docker Compose: docker compose exec -T postgres psql -U postgres < docker/postgres/seed-data.sql
--   Kubernetes:     kubectl -n infra exec -i postgresql-0 -- env PGPASSWORD=<postgres password> psql -U postgres < docker/postgres/seed-data.sql
-- Rows come from the local test cluster; users are the Keycloak test users test.manager / test.staff.

\echo Seeding product_db
\connect product_db
SET session_replication_role = replica;
COPY public.products ("Id", "Sku", "Name", "Category", "UnitOfMeasure", "Description", "IsActive", "CreatedAt", "UpdatedAt", "CreatedBy", "UpdatedBy") FROM stdin;
80606210-33bd-4c49-85dd-6c6dc9063eb9	BOLT-M8	M8 hex bolt	Fasteners	pcs	\N	t	2026-12-02 22:36:28.219022+00	2026-12-02 22:36:28.219022+00	test.manager	test.manager
f03d3ce2-54a1-4f84-8c48-9061d7fb2372	WASH-M8	M8 washer	Fasteners	pcs	\N	f	2026-12-02 22:36:42.15066+00	2026-12-02 22:39:49.931016+00	test.manager	test.manager
3eadc5fb-7095-4a63-8ec8-a52577362a6e	SMK-af8b40	Smoke bolt	Parts	pcs	\N	t	2026-12-04 20:59:49.180941+00	2026-12-04 20:59:49.180941+00	test.manager	test.manager
551e7341-1dac-4435-85ac-a0cd2a78411c	SMK-82815e	Smoke bolt	Parts	pcs	\N	t	2026-12-04 20:59:56.466946+00	2026-12-04 20:59:56.466946+00	test.manager	test.manager
663459a1-27ec-4fef-94cf-1885bd4a063e	SMK-9d619e	Smoke bolt	Parts	pcs	\N	t	2026-12-04 20:59:57.582213+00	2026-12-04 20:59:57.582213+00	test.manager	test.manager
fe524082-267e-442a-9fb2-60412dd0949e	SMK-8b6429	Smoke bolt	Parts	pcs	\N	t	2026-12-05 11:04:51.360816+00	2026-12-05 11:04:51.360816+00	test.manager	test.manager
72411fd0-0acb-43db-9453-8fb64f228e89	SMK-c01491	Smoke bolt	Parts	pcs	\N	t	2026-12-05 11:04:53.466606+00	2026-12-05 11:04:53.466606+00	test.manager	test.manager
deb71f18-a640-47d9-8baf-690d688a06cd	SMK-6289e7	Smoke bolt	Parts	pcs	\N	t	2026-12-05 11:35:13.347548+00	2026-12-05 11:35:13.347548+00	test.manager	test.manager
\.

\echo Seeding inventory_db
\connect inventory_db
SET session_replication_role = replica;
COPY public.idempotency_records ("Key", "Operation", "MovementId", "OperationId", "CreatedAt") FROM stdin;
977eb612-f512-4e09-906c-259048b44600	stock-in	3e2a2768-728c-4562-9784-2e1c5ad849ee	ebbfa40f-3e59-4a7d-bc14-3421cf7db74f	2026-12-02 22:37:03.835407+00
d1f9caf9-f9cc-40fd-b687-b47cd2911de8	stock-out	46ccf8fa-6063-4d8d-9f48-490e461a803b	8a8ffc61-d9e9-4cfb-8561-d316fa8d3738	2026-12-02 22:37:07.759981+00
15a02e20-d585-4655-b710-0ebd424daa7c	transfer	0d395124-a1d1-44ed-9911-d1a6bd7a1f4b	98a96b2a-42f2-46c2-9a30-d65dd255d64d	2026-12-02 22:37:09.789659+00
8e657022-aebe-40a7-a617-25fb8bde10db	adjustment	43f0834d-07e9-456b-a9a7-dc6d2bee8175	3b72c200-dbd2-409f-8533-726dd2d05f71	2026-12-02 22:37:11.777904+00
t-staff-1	stock-in	6a613f14-4f1b-40a5-be0a-73f606a3c733	b37ae258-82ad-4ad9-8cea-8e271bfe32e1	2026-12-02 22:39:49.738772+00
replay-test-1	stock-in	b1a337a4-9331-443b-9374-a6dba17fa115	a52182fc-7106-4adb-aada-20fb7433136d	2026-12-02 22:40:11.527902+00
bcdf8b2a-bf45-41a7-94ef-837c94f99113:c3525020-121c-47e4-a9a6-d378968c8998	stock-in	adfbf74b-0f39-4f72-9125-d3f4adb2ef8f	6157f251-eef6-41a1-85da-20f4a7e70c72	2026-12-04 20:59:50.618604+00
2b581fc1-f7c7-46ad-9bcf-858e611fcec3:f8bc939b-d469-4a15-a77a-d6f8ba03521d	stock-in	b028d3da-4e4f-492e-8aa2-830761c450b9	f4785dfc-03e7-44f2-bd9e-4c53fbebe9e4	2026-12-04 20:59:56.673254+00
3aec5f9e-fbe5-4eae-8923-c7670a8ada86:aa77d831-cfbb-44ea-adf5-fc07dbee0d74	stock-in	43305471-b393-40f0-a5c3-71afc5dce69d	a4894621-147f-40a3-b64c-0f4cb029cbde	2026-12-04 20:59:56.923364+00
0435ccdb-0c31-4005-a6fc-beb572d22c57:179e298d-e41c-4ac1-bde6-4e137298fb92	stock-in	1fe7ac99-2335-4c10-9594-8d67f74d3e2c	581a45cd-c723-46de-aceb-db4466e3be5e	2026-12-04 20:59:57.823153+00
fc11b4d4-9398-4dc4-b9b5-1e9b3e31129d:a293ff9e-da65-4a3b-a57f-340bf6489b17	stock-in	39bb2e02-2fa1-45c2-9dcf-e4b9fe1196e7	8c37ac3d-d17a-4f67-926b-e5f66adae5c9	2026-12-04 20:59:57.985813+00
42030e61-4373-4c88-93a2-dc217e455287:bde42f0a-a17d-4b3f-b6e3-ee362d7ad785	stock-in	4d5f6067-91ea-4d54-bfb8-38fddb57f9fc	3d0a1324-b4aa-4b67-a4da-3651a0b74418	2026-12-04 21:00:25.778232+00
ebab19d3-a473-4bfd-8010-8eeac7d84725:c847cd7a-da90-4a5b-9a6c-ca0464c905ef	stock-in	5bf69aee-c14e-4ecf-99d0-2a7021f32a03	97104f95-8f4e-480f-ba4e-71c24233ac07	2026-12-04 21:20:16.214823+00
94ad76aa-22a2-45af-b280-c51ec345563b:4a2f04b1-766c-4a80-8a2b-277b9f1588ac	stock-in	83c76230-b3a1-454c-adeb-04ef9c11f80b	0b3d4f4a-e5d3-46f9-8c70-782bfbabe8b3	2026-12-05 11:04:52.524179+00
e676d9ad-5268-40bc-b60c-4cfa36b9e366:8976fe6a-6794-4d6c-8c71-19d0dba9e401	stock-in	f3f29821-f274-4c18-aff3-f0a671b83a1f	a7bf26aa-085d-4c0d-9110-c8a3a3b212f6	2026-12-05 11:04:52.893905+00
319503c4-badf-457b-b588-44706d18723d:8008e1fc-6a90-4a92-9c66-3b46701854cc	stock-in	322f1900-1f77-4ec1-8d0e-b57a259b89e8	b7d67353-426c-4e32-8e83-99c54a12ab8d	2026-12-05 11:04:53.743667+00
7f609539-3925-4913-8bf9-9c189b36fe76:d07af0e6-5ae0-4976-a0ad-cb4a20eae11f	stock-in	7305ecf1-ce6b-4b74-ba8b-fb7a9489b990	ded30778-2002-4edf-ab06-0f93e374d470	2026-12-05 11:04:53.91914+00
4422e038-ca4b-463f-a1c1-62368946f877	stock-in	655c23a7-cea4-4cfb-a2c9-ec7750b2e486	a8cb3239-1070-427a-9a66-b0d4e8d0b4fe	2026-12-05 11:28:50.396466+00
a947eca5-35cb-4b67-8f76-066a7a6d4bab	stock-out	084a3828-59e6-4f5f-bccf-d240ad52d502	b85106ff-fb85-42e9-b8a4-8a8ffc89fffe	2026-12-05 11:28:55.692873+00
bd0936ed-7ceb-444a-bf20-2fd53310344e	stock-out	66551499-ec5d-4852-88dd-5767135dde4c	b836bf69-8bd2-43b8-93cb-69b38cb9b1d6	2026-12-05 11:28:57.82736+00
b2d43053-325a-459e-980f-5d5648452462	stock-in	76b627ba-4779-4a79-b8f4-1ce30bdfc354	57d53e87-2fb0-44aa-93b6-dc8c681ccfc5	2026-12-05 11:28:59.957992+00
bcf00555-ed37-4e26-9d05-ed13e5b7e83b	stock-in	1d608641-23f2-4a4c-879e-6119ff86fb0c	e0198d02-8be2-4d5d-b88b-f24dbd1eb33a	2026-12-05 11:31:33.707721+00
e17ac409-cd0f-49aa-ac54-0d6b9b166a09	stock-out	948c65f7-7624-44f8-9fc1-79e7f5e3e26b	c82604d1-ddf8-4be3-9974-423d6f77494c	2026-12-05 11:31:38.961043+00
9ee4e445-d6d6-4eb0-8c29-5fafe1168a4d	stock-out	d77fa987-80dd-4ec4-9216-699fc5b170c2	d9d909ae-a48c-4fa0-9d17-7b7af190838f	2026-12-05 11:31:39.995682+00
90f5846d-e944-487a-882e-1ad1b4b55e20	stock-in	c8d9e482-d6c4-4259-b1eb-12bc52b335ca	9103f72b-b98a-42e8-a947-402156bcf1ca	2026-12-05 11:31:42.143355+00
c0375586-7641-4b37-a73d-5149c4799b00	stock-in	5e0277a0-9a7b-4454-93b0-964926a44cee	f7e8f56a-bf14-4bd2-9a91-e420d81f4f13	2026-12-05 11:32:02.810754+00
0b8acb6a-655c-4590-bc3f-6fae82048350	stock-out	710cea2f-f7aa-4484-a442-9af664d87cb3	09972ac5-b65d-4b9a-8243-98706d72f7ef	2026-12-05 11:32:07.845114+00
909e482f-4ded-4e87-b562-5d4744930c90	stock-out	4d48fedc-92b1-4d11-967f-9e6ec0163fa9	723733c6-cfb1-4a04-93ce-0a3b0dd4619d	2026-12-05 11:32:09.938457+00
229b98c5-96e3-4316-b656-6d68f64a88f0	stock-in	f80027f2-1dca-469a-b46a-604d45a2c915	51e84d72-b79a-4e61-8304-4225b870ff56	2026-12-05 11:32:12.072244+00
61f649b5-2bb1-448d-85e2-c6c92e2a4d05	stock-in	1ba369d1-cad0-4346-9cac-fed778fcea80	7af417c3-ab2b-4704-bb30-5a36a37a9364	2026-12-05 11:32:42.160253+00
4d8b5c84-f985-4e62-89ac-a9a44fb7f591	stock-out	1a7f15a9-c1ed-4c24-aeba-150ca93d2cdf	ec411e87-ef01-4c0f-93f9-e8eb82d3fce2	2026-12-05 11:32:47.2215+00
af6dc861-13ed-4a81-b295-02657e06529c	stock-out	b79b7079-b538-4c9c-a13e-9dd18494dec3	3adc6c0c-24e0-4c78-b47d-e70729ccb25d	2026-12-05 11:32:48.287722+00
328a59e8-1765-4632-b7a5-0600e67c69b0	stock-in	8547b654-ba2b-4da5-bf33-ca2149f329f3	f64c5990-ecbc-4bb2-b92b-10f2c7f32d44	2026-12-05 11:32:50.431828+00
f85bf310-0765-4b31-92b6-b1278593d9d0	stock-in	3c8203c4-a94e-4b90-a024-a9f14c9d6c55	03d9dd86-7a17-4470-96e2-a85cf1dadce4	2026-12-05 11:33:26.316729+00
39f3d953-9e36-4a84-bbca-958e5335d632	stock-out	35ffba66-468f-41ec-a150-c0bfba28e39d	d3e408aa-0684-4d37-9edf-40dca63cead0	2026-12-05 11:33:26.342874+00
61efc07e-e73e-480a-85ce-5719f32d66cb:ab2f8914-59b5-4b70-a39a-d2b4de8c1bea	stock-in	a2eb5dce-bb7c-44a1-b353-7a7230243e03	b0e528e8-8834-4176-82aa-d10a18471dc2	2026-12-05 11:35:13.567992+00
feeae68e-689c-4170-8b3d-029bf24f80d6:c17d95b6-adc8-44a7-9d87-5a168cc86287	stock-in	2d5ce4d1-f417-44a4-8534-2ae0c3a2aab9	dd269632-893d-4191-8ca8-db6fa6581f9a	2026-12-05 11:35:13.697049+00
\.

COPY public.locations ("Id", "Code", "CreatedAt") FROM stdin;
e94940b0-ae3a-487a-a5d3-8aa5b685715d	B-02	2026-12-07 21:44:40.603965+00
f8e40fd2-439a-4ad3-a65e-ed1359bd4dc7	SMOKE-1	2026-12-07 21:44:40.603965+00
9e195669-58ad-4675-afb9-67fb8db0f8e4	C-01	2026-12-07 21:44:40.603965+00
85b33827-4bf4-450b-8b79-f4f4be4c0fbc	NTF-F4DCB9	2026-12-07 21:44:40.603965+00
0db7163f-4f09-4db3-a9e5-5c7979f8f33b	NTF-A8095E	2026-12-07 21:44:40.603965+00
5a77f733-a7d8-4922-a211-7253d856c280	DOCK-7	2026-12-07 21:44:40.603965+00
06322869-53b9-463e-8d3a-24dde37d3924	NTF-13165F	2026-12-07 21:44:40.603965+00
4a496e2f-ad9f-41d3-990c-7f9e97b31d55	NTF-FDD3F2	2026-12-07 21:44:40.603965+00
2b0190f7-522e-4ffa-802e-9917ed9690ef	A-01	2026-12-07 21:44:40.603965+00
\.

COPY public.outbox_messages ("Id", "EventType", "Payload", "OccurredAt", "PublishedAt") FROM stdin;
11d5c3ae-2119-4a45-b0c8-09eede19729e	inventory.stock-changed	{"EventId":"11d5c3ae-2119-4a45-b0c8-09eede19729e","EventType":"inventory.stock-changed","OccurredAt":"2026-12-02T22:37:03.8248782+00:00","SchemaVersion":1,"Payload":{"StockItemId":"4fe28bb4-d11d-4699-9f59-5905e40efddf","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"A-01","MovementType":"In","QuantityChange":20,"QuantityAfter":20,"Threshold":5,"OperationId":"ebbfa40f-3e59-4a7d-bc14-3421cf7db74f","Reference":"PO-1001"}}	2026-12-02 22:37:03.824878+00	2026-12-02 22:37:04.721874+00
55a0b641-d240-4b14-b097-196ce3d3ca97	inventory.stock-changed	{"EventId":"55a0b641-d240-4b14-b097-196ce3d3ca97","EventType":"inventory.stock-changed","OccurredAt":"2026-12-02T22:37:07.7598438+00:00","SchemaVersion":1,"Payload":{"StockItemId":"4fe28bb4-d11d-4699-9f59-5905e40efddf","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"A-01","MovementType":"Out","QuantityChange":-13,"QuantityAfter":7,"Threshold":5,"OperationId":"8a8ffc61-d9e9-4cfb-8561-d316fa8d3738","Reference":"SO-1"}}	2026-12-02 22:37:07.759843+00	2026-12-02 22:37:08.761369+00
01677651-4d3f-473f-9a52-76c943e84a6c	inventory.stock-changed	{"EventId":"01677651-4d3f-473f-9a52-76c943e84a6c","EventType":"inventory.stock-changed","OccurredAt":"2026-12-02T22:37:09.7875999+00:00","SchemaVersion":1,"Payload":{"StockItemId":"4fe28bb4-d11d-4699-9f59-5905e40efddf","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"A-01","MovementType":"TransferOut","QuantityChange":-3,"QuantityAfter":4,"Threshold":5,"OperationId":"98a96b2a-42f2-46c2-9a30-d65dd255d64d","Reference":null}}	2026-12-02 22:37:09.787599+00	2026-12-02 22:37:10.77573+00
3561e6ed-8fec-4cc9-a4ed-2c801dffdea2	inventory.stock-below-threshold	{"EventId":"3561e6ed-8fec-4cc9-a4ed-2c801dffdea2","EventType":"inventory.stock-below-threshold","OccurredAt":"2026-12-02T22:37:09.7877862+00:00","SchemaVersion":1,"Payload":{"StockItemId":"4fe28bb4-d11d-4699-9f59-5905e40efddf","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"A-01","Quantity":4,"Threshold":5}}	2026-12-02 22:37:09.787786+00	2026-12-02 22:37:10.779006+00
67701344-5f65-4888-a8ef-13ea35efb118	inventory.stock-changed	{"EventId":"67701344-5f65-4888-a8ef-13ea35efb118","EventType":"inventory.stock-changed","OccurredAt":"2026-12-02T22:37:09.7896088+00:00","SchemaVersion":1,"Payload":{"StockItemId":"6646db74-c711-4369-9475-7b4a1d799348","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"B-02","MovementType":"TransferIn","QuantityChange":3,"QuantityAfter":3,"Threshold":0,"OperationId":"98a96b2a-42f2-46c2-9a30-d65dd255d64d","Reference":null}}	2026-12-02 22:37:09.789608+00	2026-12-02 22:37:10.782862+00
c7931e8a-7cae-4879-a154-03667a28f34c	inventory.stock-changed	{"EventId":"c7931e8a-7cae-4879-a154-03667a28f34c","EventType":"inventory.stock-changed","OccurredAt":"2026-12-02T22:37:11.7777459+00:00","SchemaVersion":1,"Payload":{"StockItemId":"6646db74-c711-4369-9475-7b4a1d799348","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"B-02","MovementType":"Adjustment","QuantityChange":-1,"QuantityAfter":2,"Threshold":0,"OperationId":"3b72c200-dbd2-409f-8533-726dd2d05f71","Reference":null}}	2026-12-02 22:37:11.777745+00	2026-12-02 22:37:12.794761+00
f4c5e542-ded3-40f3-a3c3-7fe874536eb5	inventory.stock-changed	{"EventId":"f4c5e542-ded3-40f3-a3c3-7fe874536eb5","EventType":"inventory.stock-changed","OccurredAt":"2026-12-02T22:39:49.7292966+00:00","SchemaVersion":1,"Payload":{"StockItemId":"d67dde6b-c064-42e2-aa91-830c77c73b52","ProductId":"f03d3ce2-54a1-4f84-8c48-9061d7fb2372","Location":"C-01","MovementType":"In","QuantityChange":5,"QuantityAfter":5,"Threshold":0,"OperationId":"b37ae258-82ad-4ad9-8cea-8e271bfe32e1","Reference":null}}	2026-12-02 22:39:49.729296+00	2026-12-02 22:39:50.815954+00
353f231e-2337-473a-acec-fe0305cce151	inventory.stock-changed	{"EventId":"353f231e-2337-473a-acec-fe0305cce151","EventType":"inventory.stock-changed","OccurredAt":"2026-12-02T22:39:50.0948094+00:00","SchemaVersion":1,"Payload":{"StockItemId":"d67dde6b-c064-42e2-aa91-830c77c73b52","ProductId":"f03d3ce2-54a1-4f84-8c48-9061d7fb2372","Location":"C-01","MovementType":"Out","QuantityChange":-1,"QuantityAfter":4,"Threshold":0,"OperationId":"302b0eac-aed4-4797-86e2-580e9246d7ed","Reference":null}}	2026-12-02 22:39:50.094809+00	2026-12-02 22:39:50.822985+00
f9ccdc49-1a1c-4786-8cf8-c9a1afdda568	inventory.stock-changed	{"EventId":"f9ccdc49-1a1c-4786-8cf8-c9a1afdda568","EventType":"inventory.stock-changed","OccurredAt":"2026-12-02T22:40:11.527812+00:00","SchemaVersion":1,"Payload":{"StockItemId":"4fe28bb4-d11d-4699-9f59-5905e40efddf","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"A-01","MovementType":"In","QuantityChange":2,"QuantityAfter":6,"Threshold":5,"OperationId":"a52182fc-7106-4adb-aada-20fb7433136d","Reference":null}}	2026-12-02 22:40:11.527812+00	2026-12-02 22:40:12.885216+00
1cb7cb11-57df-460d-bd98-814aadeb0990	inventory.stock-changed	{"EventId":"1cb7cb11-57df-460d-bd98-814aadeb0990","EventType":"inventory.stock-changed","OccurredAt":"2026-12-04T20:59:50.6003937+00:00","SchemaVersion":1,"Payload":{"StockItemId":"2673830a-1e12-4943-b2bb-537828e4ea03","ProductId":"3eadc5fb-7095-4a63-8ec8-a52577362a6e","Location":"SMOKE-1","MovementType":"In","QuantityChange":4,"QuantityAfter":4,"Threshold":0,"OperationId":"6157f251-eef6-41a1-85da-20f4a7e70c72","Reference":"DN-1"}}	2026-12-04 20:59:50.600393+00	2026-12-04 20:59:51.458306+00
d0c11128-5317-4561-a0b6-6e20f99a6e48	inventory.stock-changed	{"EventId":"d0c11128-5317-4561-a0b6-6e20f99a6e48","EventType":"inventory.stock-changed","OccurredAt":"2026-12-04T20:59:56.6731468+00:00","SchemaVersion":1,"Payload":{"StockItemId":"e5197959-d463-4447-8bdd-df0424054556","ProductId":"551e7341-1dac-4435-85ac-a0cd2a78411c","Location":"SMOKE-1","MovementType":"In","QuantityChange":4,"QuantityAfter":4,"Threshold":0,"OperationId":"f4785dfc-03e7-44f2-bd9e-4c53fbebe9e4","Reference":"DN-1"}}	2026-12-04 20:59:56.673146+00	2026-12-04 20:59:57.500496+00
0f07b528-5d1d-42b5-be11-af8a2c7ef0f8	inventory.stock-changed	{"EventId":"0f07b528-5d1d-42b5-be11-af8a2c7ef0f8","EventType":"inventory.stock-changed","OccurredAt":"2026-12-04T20:59:56.9232573+00:00","SchemaVersion":1,"Payload":{"StockItemId":"e5197959-d463-4447-8bdd-df0424054556","ProductId":"551e7341-1dac-4435-85ac-a0cd2a78411c","Location":"SMOKE-1","MovementType":"In","QuantityChange":6,"QuantityAfter":10,"Threshold":0,"OperationId":"a4894621-147f-40a3-b64c-0f4cb029cbde","Reference":"DN-1"}}	2026-12-04 20:59:56.923257+00	2026-12-04 20:59:57.502785+00
20157e47-eaff-4aaa-9df7-30e6ba9920a9	inventory.stock-changed	{"EventId":"20157e47-eaff-4aaa-9df7-30e6ba9920a9","EventType":"inventory.stock-changed","OccurredAt":"2026-12-04T20:59:57.8230746+00:00","SchemaVersion":1,"Payload":{"StockItemId":"b7b10107-7ac0-4e52-93cb-9135f0c08d9c","ProductId":"663459a1-27ec-4fef-94cf-1885bd4a063e","Location":"SMOKE-1","MovementType":"In","QuantityChange":4,"QuantityAfter":4,"Threshold":0,"OperationId":"581a45cd-c723-46de-aceb-db4466e3be5e","Reference":"DN-1"}}	2026-12-04 20:59:57.823074+00	2026-12-04 20:59:59.515215+00
201e6dad-96bf-497b-bbbd-180f83f38d58	inventory.stock-changed	{"EventId":"201e6dad-96bf-497b-bbbd-180f83f38d58","EventType":"inventory.stock-changed","OccurredAt":"2026-12-04T20:59:57.9857258+00:00","SchemaVersion":1,"Payload":{"StockItemId":"b7b10107-7ac0-4e52-93cb-9135f0c08d9c","ProductId":"663459a1-27ec-4fef-94cf-1885bd4a063e","Location":"SMOKE-1","MovementType":"In","QuantityChange":6,"QuantityAfter":10,"Threshold":0,"OperationId":"8c37ac3d-d17a-4f67-926b-e5f66adae5c9","Reference":"DN-1"}}	2026-12-04 20:59:57.985725+00	2026-12-04 20:59:59.519383+00
f8510154-0653-4843-8c87-139de0b2e163	inventory.stock-changed	{"EventId":"f8510154-0653-4843-8c87-139de0b2e163","EventType":"inventory.stock-changed","OccurredAt":"2026-12-04T21:00:25.763949+00:00","SchemaVersion":1,"Payload":{"StockItemId":"b7b10107-7ac0-4e52-93cb-9135f0c08d9c","ProductId":"663459a1-27ec-4fef-94cf-1885bd4a063e","Location":"SMOKE-1","MovementType":"In","QuantityChange":5,"QuantityAfter":15,"Threshold":0,"OperationId":"3d0a1324-b4aa-4b67-a4da-3651a0b74418","Reference":"PO bdaee0e1-dde8-418d-a496-d59c1a3aea55"}}	2026-12-04 21:00:25.763949+00	2026-12-04 21:00:27.438557+00
402ed50e-4b17-434a-aa5a-10caddcc862f	inventory.stock-changed	{"EventId":"402ed50e-4b17-434a-aa5a-10caddcc862f","EventType":"inventory.stock-changed","OccurredAt":"2026-12-04T21:20:16.1799663+00:00","SchemaVersion":1,"Payload":{"StockItemId":"4fe28bb4-d11d-4699-9f59-5905e40efddf","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"A-01","MovementType":"In","QuantityChange":12,"QuantityAfter":18,"Threshold":5,"OperationId":"97104f95-8f4e-480f-ba4e-71c24233ac07","Reference":"DN-7781"}}	2026-12-04 21:20:16.179966+00	2026-12-04 21:20:17.450278+00
e3da39fb-72f6-4b5c-a988-dc35926685c3	inventory.stock-changed	{"EventId":"e3da39fb-72f6-4b5c-a988-dc35926685c3","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:04:52.5109029+00:00","SchemaVersion":1,"Payload":{"StockItemId":"ae405524-21d0-4d30-a1df-5c39160c4cbd","ProductId":"fe524082-267e-442a-9fb2-60412dd0949e","Location":"SMOKE-1","MovementType":"In","QuantityChange":4,"QuantityAfter":4,"Threshold":0,"OperationId":"0b3d4f4a-e5d3-46f9-8c70-782bfbabe8b3","Reference":"DN-1"}}	2026-12-05 11:04:52.510902+00	2026-12-05 11:04:54.068481+00
202b0f03-78a9-4064-a6ce-f5e00baa6dd0	inventory.stock-changed	{"EventId":"202b0f03-78a9-4064-a6ce-f5e00baa6dd0","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:04:52.8937986+00:00","SchemaVersion":1,"Payload":{"StockItemId":"ae405524-21d0-4d30-a1df-5c39160c4cbd","ProductId":"fe524082-267e-442a-9fb2-60412dd0949e","Location":"SMOKE-1","MovementType":"In","QuantityChange":6,"QuantityAfter":10,"Threshold":0,"OperationId":"a7bf26aa-085d-4c0d-9110-c8a3a3b212f6","Reference":"DN-1"}}	2026-12-05 11:04:52.893798+00	2026-12-05 11:04:54.073705+00
a6de95ba-2492-482c-8d91-3fdc36640dbc	inventory.stock-changed	{"EventId":"a6de95ba-2492-482c-8d91-3fdc36640dbc","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:04:53.7435683+00:00","SchemaVersion":1,"Payload":{"StockItemId":"3680c677-e37e-4769-b003-e38f8eb9f789","ProductId":"72411fd0-0acb-43db-9453-8fb64f228e89","Location":"SMOKE-1","MovementType":"In","QuantityChange":4,"QuantityAfter":4,"Threshold":0,"OperationId":"b7d67353-426c-4e32-8e83-99c54a12ab8d","Reference":"DN-1"}}	2026-12-05 11:04:53.743568+00	2026-12-05 11:04:54.077536+00
03a53fea-3c34-41c2-b571-4fc9024f506d	inventory.stock-changed	{"EventId":"03a53fea-3c34-41c2-b571-4fc9024f506d","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:04:53.9190085+00:00","SchemaVersion":1,"Payload":{"StockItemId":"3680c677-e37e-4769-b003-e38f8eb9f789","ProductId":"72411fd0-0acb-43db-9453-8fb64f228e89","Location":"SMOKE-1","MovementType":"In","QuantityChange":6,"QuantityAfter":10,"Threshold":0,"OperationId":"ded30778-2002-4edf-ab06-0f93e374d470","Reference":"DN-1"}}	2026-12-05 11:04:53.919008+00	2026-12-05 11:04:54.080042+00
d9cb3a24-00db-404a-9c16-f0951a45a114	inventory.stock-changed	{"EventId":"d9cb3a24-00db-404a-9c16-f0951a45a114","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:28:50.3963886+00:00","SchemaVersion":1,"Payload":{"StockItemId":"64d111ed-7498-4e86-b9ac-06ee9a3d1ed3","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"NTF-13165F","MovementType":"In","QuantityChange":10,"QuantityAfter":10,"Threshold":5,"OperationId":"a8cb3239-1070-427a-9a66-b0d4e8d0b4fe","Reference":null}}	2026-12-05 11:28:50.396388+00	2026-12-05 11:28:51.386227+00
e45bb6a2-5595-4011-9f5c-e1e44c30fb5c	inventory.stock-changed	{"EventId":"e45bb6a2-5595-4011-9f5c-e1e44c30fb5c","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:28:55.6889661+00:00","SchemaVersion":1,"Payload":{"StockItemId":"64d111ed-7498-4e86-b9ac-06ee9a3d1ed3","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"NTF-13165F","MovementType":"Out","QuantityChange":-7,"QuantityAfter":3,"Threshold":5,"OperationId":"b85106ff-fb85-42e9-b8a4-8a8ffc89fffe","Reference":null}}	2026-12-05 11:28:55.688966+00	2026-12-05 11:28:57.403896+00
95aa9359-97ed-4dfb-a46f-eaa7077475fa	inventory.stock-below-threshold	{"EventId":"95aa9359-97ed-4dfb-a46f-eaa7077475fa","EventType":"inventory.stock-below-threshold","OccurredAt":"2026-12-05T11:28:55.6892373+00:00","SchemaVersion":1,"Payload":{"StockItemId":"64d111ed-7498-4e86-b9ac-06ee9a3d1ed3","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"NTF-13165F","Quantity":3,"Threshold":5}}	2026-12-05 11:28:55.689237+00	2026-12-05 11:28:57.406017+00
381f6081-4792-4a03-98e4-148933b5ec3f	inventory.stock-changed	{"EventId":"381f6081-4792-4a03-98e4-148933b5ec3f","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:28:57.8271593+00:00","SchemaVersion":1,"Payload":{"StockItemId":"64d111ed-7498-4e86-b9ac-06ee9a3d1ed3","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"NTF-13165F","MovementType":"Out","QuantityChange":-1,"QuantityAfter":2,"Threshold":5,"OperationId":"b836bf69-8bd2-43b8-93cb-69b38cb9b1d6","Reference":null}}	2026-12-05 11:28:57.827159+00	2026-12-05 11:28:59.425168+00
218879dc-9eca-47d5-8d87-24e8814ab0b1	inventory.stock-changed	{"EventId":"218879dc-9eca-47d5-8d87-24e8814ab0b1","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:28:59.9578945+00:00","SchemaVersion":1,"Payload":{"StockItemId":"64d111ed-7498-4e86-b9ac-06ee9a3d1ed3","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"NTF-13165F","MovementType":"In","QuantityChange":10,"QuantityAfter":12,"Threshold":5,"OperationId":"57d53e87-2fb0-44aa-93b6-dc8c681ccfc5","Reference":null}}	2026-12-05 11:28:59.957894+00	2026-12-05 11:29:01.440569+00
d9d21cc6-cc4d-47f7-8d73-b35afc3b6555	inventory.stock-changed	{"EventId":"d9d21cc6-cc4d-47f7-8d73-b35afc3b6555","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:31:33.7076561+00:00","SchemaVersion":1,"Payload":{"StockItemId":"be0130fd-ec83-47b1-82e5-88ab74ca9a1b","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"NTF-A8095E","MovementType":"In","QuantityChange":10,"QuantityAfter":10,"Threshold":5,"OperationId":"e0198d02-8be2-4d5d-b88b-f24dbd1eb33a","Reference":null}}	2026-12-05 11:31:33.707656+00	2026-12-05 11:31:35.603205+00
3395bbc2-45a4-4c00-8f52-af90ba3e148b	inventory.stock-changed	{"EventId":"3395bbc2-45a4-4c00-8f52-af90ba3e148b","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:31:38.9608966+00:00","SchemaVersion":1,"Payload":{"StockItemId":"be0130fd-ec83-47b1-82e5-88ab74ca9a1b","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"NTF-A8095E","MovementType":"Out","QuantityChange":-7,"QuantityAfter":3,"Threshold":5,"OperationId":"c82604d1-ddf8-4be3-9974-423d6f77494c","Reference":null}}	2026-12-05 11:31:38.960896+00	2026-12-05 11:31:39.626917+00
ff3f66e0-b3df-4df2-9580-b7988cc95ab4	inventory.stock-below-threshold	{"EventId":"ff3f66e0-b3df-4df2-9580-b7988cc95ab4","EventType":"inventory.stock-below-threshold","OccurredAt":"2026-12-05T11:31:38.9609783+00:00","SchemaVersion":1,"Payload":{"StockItemId":"be0130fd-ec83-47b1-82e5-88ab74ca9a1b","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"NTF-A8095E","Quantity":3,"Threshold":5}}	2026-12-05 11:31:38.960978+00	2026-12-05 11:31:39.629187+00
0f149262-2884-4bb2-aa89-6fefd7838453	inventory.stock-changed	{"EventId":"0f149262-2884-4bb2-aa89-6fefd7838453","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:31:39.995625+00:00","SchemaVersion":1,"Payload":{"StockItemId":"be0130fd-ec83-47b1-82e5-88ab74ca9a1b","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"NTF-A8095E","MovementType":"Out","QuantityChange":-1,"QuantityAfter":2,"Threshold":5,"OperationId":"d9d909ae-a48c-4fa0-9d17-7b7af190838f","Reference":null}}	2026-12-05 11:31:39.995625+00	2026-12-05 11:31:41.651557+00
8d5d2110-e184-4ea0-ac0b-771858b25e07	inventory.stock-changed	{"EventId":"8d5d2110-e184-4ea0-ac0b-771858b25e07","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:31:42.1433023+00:00","SchemaVersion":1,"Payload":{"StockItemId":"be0130fd-ec83-47b1-82e5-88ab74ca9a1b","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"NTF-A8095E","MovementType":"In","QuantityChange":10,"QuantityAfter":12,"Threshold":5,"OperationId":"9103f72b-b98a-42e8-a947-402156bcf1ca","Reference":null}}	2026-12-05 11:31:42.143302+00	2026-12-05 11:31:43.674765+00
cb0faeae-b492-412c-914a-d148fa235a46	inventory.stock-changed	{"EventId":"cb0faeae-b492-412c-914a-d148fa235a46","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:32:02.8107021+00:00","SchemaVersion":1,"Payload":{"StockItemId":"5c05bbb7-e74d-4f0b-887b-92d21fea0af7","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"NTF-FDD3F2","MovementType":"In","QuantityChange":10,"QuantityAfter":10,"Threshold":5,"OperationId":"f7e8f56a-bf14-4bd2-9a91-e420d81f4f13","Reference":null}}	2026-12-05 11:32:02.810702+00	2026-12-05 11:32:03.717799+00
9f43058f-e82c-45eb-b7d8-fe8f063bbe7a	inventory.stock-changed	{"EventId":"9f43058f-e82c-45eb-b7d8-fe8f063bbe7a","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:32:07.8450285+00:00","SchemaVersion":1,"Payload":{"StockItemId":"5c05bbb7-e74d-4f0b-887b-92d21fea0af7","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"NTF-FDD3F2","MovementType":"Out","QuantityChange":-7,"QuantityAfter":3,"Threshold":5,"OperationId":"09972ac5-b65d-4b9a-8243-98706d72f7ef","Reference":null}}	2026-12-05 11:32:07.845028+00	2026-12-05 11:32:09.746614+00
1911f3db-5677-4cbf-bacc-3a32f15998bb	inventory.stock-below-threshold	{"EventId":"1911f3db-5677-4cbf-bacc-3a32f15998bb","EventType":"inventory.stock-below-threshold","OccurredAt":"2026-12-05T11:32:07.8450925+00:00","SchemaVersion":1,"Payload":{"StockItemId":"5c05bbb7-e74d-4f0b-887b-92d21fea0af7","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"NTF-FDD3F2","Quantity":3,"Threshold":5}}	2026-12-05 11:32:07.845092+00	2026-12-05 11:32:09.748952+00
4b96dcdd-6cba-4d3c-8c26-c658e569f8a6	inventory.stock-changed	{"EventId":"4b96dcdd-6cba-4d3c-8c26-c658e569f8a6","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:32:09.9383934+00:00","SchemaVersion":1,"Payload":{"StockItemId":"5c05bbb7-e74d-4f0b-887b-92d21fea0af7","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"NTF-FDD3F2","MovementType":"Out","QuantityChange":-1,"QuantityAfter":2,"Threshold":5,"OperationId":"723733c6-cfb1-4a04-93ce-0a3b0dd4619d","Reference":null}}	2026-12-05 11:32:09.938393+00	2026-12-05 11:32:11.759962+00
c3eb522a-2545-4141-864f-dbb75620c652	inventory.stock-changed	{"EventId":"c3eb522a-2545-4141-864f-dbb75620c652","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:32:12.0721963+00:00","SchemaVersion":1,"Payload":{"StockItemId":"5c05bbb7-e74d-4f0b-887b-92d21fea0af7","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"NTF-FDD3F2","MovementType":"In","QuantityChange":10,"QuantityAfter":12,"Threshold":5,"OperationId":"51e84d72-b79a-4e61-8304-4225b870ff56","Reference":null}}	2026-12-05 11:32:12.072196+00	2026-12-05 11:32:13.784204+00
ae19aae1-c4d6-4783-a751-9df0574981a6	inventory.stock-changed	{"EventId":"ae19aae1-c4d6-4783-a751-9df0574981a6","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:32:42.160195+00:00","SchemaVersion":1,"Payload":{"StockItemId":"63a44c9a-f987-48bf-bc16-7a7c8fa588ed","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"NTF-F4DCB9","MovementType":"In","QuantityChange":10,"QuantityAfter":10,"Threshold":5,"OperationId":"7af417c3-ab2b-4704-bb30-5a36a37a9364","Reference":null}}	2026-12-05 11:32:42.160195+00	2026-12-05 11:32:43.82745+00
489a6fce-821a-4ba3-b10a-60d62294e452	inventory.stock-changed	{"EventId":"489a6fce-821a-4ba3-b10a-60d62294e452","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:32:47.2213372+00:00","SchemaVersion":1,"Payload":{"StockItemId":"63a44c9a-f987-48bf-bc16-7a7c8fa588ed","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"NTF-F4DCB9","MovementType":"Out","QuantityChange":-7,"QuantityAfter":3,"Threshold":5,"OperationId":"ec411e87-ef01-4c0f-93f9-e8eb82d3fce2","Reference":null}}	2026-12-05 11:32:47.221337+00	2026-12-05 11:32:47.847098+00
6f5e6972-dcf5-471f-b8b0-c0deb17b1260	inventory.stock-below-threshold	{"EventId":"6f5e6972-dcf5-471f-b8b0-c0deb17b1260","EventType":"inventory.stock-below-threshold","OccurredAt":"2026-12-05T11:32:47.2214762+00:00","SchemaVersion":1,"Payload":{"StockItemId":"63a44c9a-f987-48bf-bc16-7a7c8fa588ed","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"NTF-F4DCB9","Quantity":3,"Threshold":5}}	2026-12-05 11:32:47.221476+00	2026-12-05 11:32:47.850129+00
90610cf4-0e1d-445e-acf0-cca1c7cbcbd1	inventory.stock-changed	{"EventId":"90610cf4-0e1d-445e-acf0-cca1c7cbcbd1","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:32:48.2876767+00:00","SchemaVersion":1,"Payload":{"StockItemId":"63a44c9a-f987-48bf-bc16-7a7c8fa588ed","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"NTF-F4DCB9","MovementType":"Out","QuantityChange":-1,"QuantityAfter":2,"Threshold":5,"OperationId":"3adc6c0c-24e0-4c78-b47d-e70729ccb25d","Reference":null}}	2026-12-05 11:32:48.287676+00	2026-12-05 11:32:49.86809+00
fc48ec4a-2206-4d55-b587-d0d11bc228a3	inventory.stock-changed	{"EventId":"fc48ec4a-2206-4d55-b587-d0d11bc228a3","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:32:50.431765+00:00","SchemaVersion":1,"Payload":{"StockItemId":"63a44c9a-f987-48bf-bc16-7a7c8fa588ed","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"NTF-F4DCB9","MovementType":"In","QuantityChange":10,"QuantityAfter":12,"Threshold":5,"OperationId":"f64c5990-ecbc-4bb2-b92b-10f2c7f32d44","Reference":null}}	2026-12-05 11:32:50.431765+00	2026-12-05 11:32:51.898713+00
98869e04-eaec-40ed-bf3b-92c5a86bc01b	inventory.stock-changed	{"EventId":"98869e04-eaec-40ed-bf3b-92c5a86bc01b","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:33:26.3166827+00:00","SchemaVersion":1,"Payload":{"StockItemId":"0d784237-ca2d-4adb-96ce-d55c659ae084","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"DOCK-7","MovementType":"In","QuantityChange":8,"QuantityAfter":8,"Threshold":6,"OperationId":"03d9dd86-7a17-4470-96e2-a85cf1dadce4","Reference":null}}	2026-12-05 11:33:26.316682+00	2026-12-05 11:33:27.951388+00
05c33dab-674c-4000-800a-9fcb6a503862	inventory.stock-changed	{"EventId":"05c33dab-674c-4000-800a-9fcb6a503862","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:33:26.3427883+00:00","SchemaVersion":1,"Payload":{"StockItemId":"0d784237-ca2d-4adb-96ce-d55c659ae084","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"DOCK-7","MovementType":"Out","QuantityChange":-5,"QuantityAfter":3,"Threshold":6,"OperationId":"d3e408aa-0684-4d37-9edf-40dca63cead0","Reference":null}}	2026-12-05 11:33:26.342788+00	2026-12-05 11:33:27.954621+00
984f3005-9cec-49b3-a835-a2dab717b915	inventory.stock-below-threshold	{"EventId":"984f3005-9cec-49b3-a835-a2dab717b915","EventType":"inventory.stock-below-threshold","OccurredAt":"2026-12-05T11:33:26.3428373+00:00","SchemaVersion":1,"Payload":{"StockItemId":"0d784237-ca2d-4adb-96ce-d55c659ae084","ProductId":"80606210-33bd-4c49-85dd-6c6dc9063eb9","Location":"DOCK-7","Quantity":3,"Threshold":6}}	2026-12-05 11:33:26.342837+00	2026-12-05 11:33:27.956072+00
323a237b-c5b0-4a33-be7e-dd97d13774a6	inventory.stock-changed	{"EventId":"323a237b-c5b0-4a33-be7e-dd97d13774a6","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:35:13.5679471+00:00","SchemaVersion":1,"Payload":{"StockItemId":"b341d533-1a8f-4cd3-b519-900add259da1","ProductId":"deb71f18-a640-47d9-8baf-690d688a06cd","Location":"SMOKE-1","MovementType":"In","QuantityChange":4,"QuantityAfter":4,"Threshold":0,"OperationId":"b0e528e8-8834-4176-82aa-d10a18471dc2","Reference":"DN-1"}}	2026-12-05 11:35:13.567947+00	2026-12-05 11:35:14.064691+00
a64b3e5e-0481-4778-9a7b-b32a6b48f74e	inventory.stock-changed	{"EventId":"a64b3e5e-0481-4778-9a7b-b32a6b48f74e","EventType":"inventory.stock-changed","OccurredAt":"2026-12-05T11:35:13.6970025+00:00","SchemaVersion":1,"Payload":{"StockItemId":"b341d533-1a8f-4cd3-b519-900add259da1","ProductId":"deb71f18-a640-47d9-8baf-690d688a06cd","Location":"SMOKE-1","MovementType":"In","QuantityChange":6,"QuantityAfter":10,"Threshold":0,"OperationId":"dd269632-893d-4191-8ca8-db6fa6581f9a","Reference":"DN-1"}}	2026-12-05 11:35:13.697002+00	2026-12-05 11:35:14.069756+00
\.

COPY public.stock_items ("Id", "ProductId", "Location", "Quantity", "Threshold", "CreatedAt", "UpdatedAt") FROM stdin;
6646db74-c711-4369-9475-7b4a1d799348	80606210-33bd-4c49-85dd-6c6dc9063eb9	B-02	2	0	2026-12-02 22:37:09.789753+00	2026-12-02 22:37:11.777929+00
d67dde6b-c064-42e2-aa91-830c77c73b52	f03d3ce2-54a1-4f84-8c48-9061d7fb2372	C-01	4	0	2026-12-02 22:39:49.747616+00	2026-12-02 22:39:50.094955+00
2673830a-1e12-4943-b2bb-537828e4ea03	3eadc5fb-7095-4a63-8ec8-a52577362a6e	SMOKE-1	4	0	2026-12-04 20:59:50.630582+00	2026-12-04 20:59:50.630582+00
e5197959-d463-4447-8bdd-df0424054556	551e7341-1dac-4435-85ac-a0cd2a78411c	SMOKE-1	10	0	2026-12-04 20:59:56.673307+00	2026-12-04 20:59:56.923385+00
b7b10107-7ac0-4e52-93cb-9135f0c08d9c	663459a1-27ec-4fef-94cf-1885bd4a063e	SMOKE-1	15	0	2026-12-04 20:59:57.823185+00	2026-12-04 21:00:25.787611+00
4fe28bb4-d11d-4699-9f59-5905e40efddf	80606210-33bd-4c49-85dd-6c6dc9063eb9	A-01	18	5	2026-12-02 22:37:03.844145+00	2026-12-04 21:20:16.229429+00
ae405524-21d0-4d30-a1df-5c39160c4cbd	fe524082-267e-442a-9fb2-60412dd0949e	SMOKE-1	10	0	2026-12-05 11:04:52.533844+00	2026-12-05 11:04:52.893951+00
3680c677-e37e-4769-b003-e38f8eb9f789	72411fd0-0acb-43db-9453-8fb64f228e89	SMOKE-1	10	0	2026-12-05 11:04:53.743694+00	2026-12-05 11:04:53.919183+00
64d111ed-7498-4e86-b9ac-06ee9a3d1ed3	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-13165F	12	5	2026-12-05 11:28:50.396505+00	2026-12-05 11:28:59.958013+00
be0130fd-ec83-47b1-82e5-88ab74ca9a1b	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-A8095E	12	5	2026-12-05 11:31:33.707741+00	2026-12-05 11:31:42.143373+00
5c05bbb7-e74d-4f0b-887b-92d21fea0af7	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-FDD3F2	12	5	2026-12-05 11:32:02.81078+00	2026-12-05 11:32:12.072261+00
63a44c9a-f987-48bf-bc16-7a7c8fa588ed	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-F4DCB9	12	5	2026-12-05 11:32:42.160269+00	2026-12-05 11:32:50.431846+00
0d784237-ca2d-4adb-96ce-d55c659ae084	80606210-33bd-4c49-85dd-6c6dc9063eb9	DOCK-7	3	6	2026-12-05 11:33:26.316788+00	2026-12-05 11:33:26.342932+00
b341d533-1a8f-4cd3-b519-900add259da1	deb71f18-a640-47d9-8baf-690d688a06cd	SMOKE-1	10	0	2026-12-05 11:35:13.56801+00	2026-12-05 11:35:13.697069+00
\.

COPY public.stock_movements ("Id", "StockItemId", "ProductId", "Location", "Type", "Quantity", "QuantityAfter", "Reason", "Reference", "PerformedBy", "OperationId", "OccurredAt") FROM stdin;
3e2a2768-728c-4562-9784-2e1c5ad849ee	4fe28bb4-d11d-4699-9f59-5905e40efddf	80606210-33bd-4c49-85dd-6c6dc9063eb9	A-01	In	20	20	\N	PO-1001	test.manager	ebbfa40f-3e59-4a7d-bc14-3421cf7db74f	2026-12-02 22:37:03.812459+00
46ccf8fa-6063-4d8d-9f48-490e461a803b	4fe28bb4-d11d-4699-9f59-5905e40efddf	80606210-33bd-4c49-85dd-6c6dc9063eb9	A-01	Out	-13	7	\N	SO-1	test.manager	8a8ffc61-d9e9-4cfb-8561-d316fa8d3738	2026-12-02 22:37:07.759376+00
0d395124-a1d1-44ed-9911-d1a6bd7a1f4b	4fe28bb4-d11d-4699-9f59-5905e40efddf	80606210-33bd-4c49-85dd-6c6dc9063eb9	A-01	TransferOut	-3	4	\N	\N	test.manager	98a96b2a-42f2-46c2-9a30-d65dd255d64d	2026-12-02 22:37:09.787107+00
5d2bac2d-da73-4b6d-a3a0-e3e7240a7f5e	6646db74-c711-4369-9475-7b4a1d799348	80606210-33bd-4c49-85dd-6c6dc9063eb9	B-02	TransferIn	3	3	\N	\N	test.manager	98a96b2a-42f2-46c2-9a30-d65dd255d64d	2026-12-02 22:37:09.787107+00
43f0834d-07e9-456b-a9a7-dc6d2bee8175	6646db74-c711-4369-9475-7b4a1d799348	80606210-33bd-4c49-85dd-6c6dc9063eb9	B-02	Adjustment	-1	2	Damaged	\N	test.manager	3b72c200-dbd2-409f-8533-726dd2d05f71	2026-12-02 22:37:11.777662+00
6a613f14-4f1b-40a5-be0a-73f606a3c733	d67dde6b-c064-42e2-aa91-830c77c73b52	f03d3ce2-54a1-4f84-8c48-9061d7fb2372	C-01	In	5	5	\N	\N	test.staff	b37ae258-82ad-4ad9-8cea-8e271bfe32e1	2026-12-02 22:39:49.717177+00
d8eaf9b4-debb-484c-9e61-b0f0a60b051c	d67dde6b-c064-42e2-aa91-830c77c73b52	f03d3ce2-54a1-4f84-8c48-9061d7fb2372	C-01	Out	-1	4	\N	\N	test.manager	302b0eac-aed4-4797-86e2-580e9246d7ed	2026-12-02 22:39:50.094459+00
b1a337a4-9331-443b-9374-a6dba17fa115	4fe28bb4-d11d-4699-9f59-5905e40efddf	80606210-33bd-4c49-85dd-6c6dc9063eb9	A-01	In	2	6	\N	\N	test.manager	a52182fc-7106-4adb-aada-20fb7433136d	2026-12-02 22:40:11.527704+00
adfbf74b-0f39-4f72-9125-d3f4adb2ef8f	2673830a-1e12-4943-b2bb-537828e4ea03	3eadc5fb-7095-4a63-8ec8-a52577362a6e	SMOKE-1	In	4	4	Purchase order receipt	DN-1	test.staff	6157f251-eef6-41a1-85da-20f4a7e70c72	2026-12-04 20:59:50.586207+00
b028d3da-4e4f-492e-8aa2-830761c450b9	e5197959-d463-4447-8bdd-df0424054556	551e7341-1dac-4435-85ac-a0cd2a78411c	SMOKE-1	In	4	4	Purchase order receipt	DN-1	test.staff	f4785dfc-03e7-44f2-bd9e-4c53fbebe9e4	2026-12-04 20:59:56.673067+00
43305471-b393-40f0-a5c3-71afc5dce69d	e5197959-d463-4447-8bdd-df0424054556	551e7341-1dac-4435-85ac-a0cd2a78411c	SMOKE-1	In	6	10	Purchase order receipt	DN-1	test.staff	a4894621-147f-40a3-b64c-0f4cb029cbde	2026-12-04 20:59:56.923128+00
1fe7ac99-2335-4c10-9594-8d67f74d3e2c	b7b10107-7ac0-4e52-93cb-9135f0c08d9c	663459a1-27ec-4fef-94cf-1885bd4a063e	SMOKE-1	In	4	4	Purchase order receipt	DN-1	test.staff	581a45cd-c723-46de-aceb-db4466e3be5e	2026-12-04 20:59:57.823032+00
39bb2e02-2fa1-45c2-9dcf-e4b9fe1196e7	b7b10107-7ac0-4e52-93cb-9135f0c08d9c	663459a1-27ec-4fef-94cf-1885bd4a063e	SMOKE-1	In	6	10	Purchase order receipt	DN-1	test.staff	8c37ac3d-d17a-4f67-926b-e5f66adae5c9	2026-12-04 20:59:57.985646+00
4d5f6067-91ea-4d54-bfb8-38fddb57f9fc	b7b10107-7ac0-4e52-93cb-9135f0c08d9c	663459a1-27ec-4fef-94cf-1885bd4a063e	SMOKE-1	In	5	15	Purchase order receipt	PO bdaee0e1-dde8-418d-a496-d59c1a3aea55	test.staff	3d0a1324-b4aa-4b67-a4da-3651a0b74418	2026-12-04 21:00:25.740396+00
5bf69aee-c14e-4ecf-99d0-2a7021f32a03	4fe28bb4-d11d-4699-9f59-5905e40efddf	80606210-33bd-4c49-85dd-6c6dc9063eb9	A-01	In	12	18	Purchase order receipt	DN-7781	test.manager	97104f95-8f4e-480f-ba4e-71c24233ac07	2026-12-04 21:20:16.138496+00
83c76230-b3a1-454c-adeb-04ef9c11f80b	ae405524-21d0-4d30-a1df-5c39160c4cbd	fe524082-267e-442a-9fb2-60412dd0949e	SMOKE-1	In	4	4	Purchase order receipt	DN-1	test.staff	0b3d4f4a-e5d3-46f9-8c70-782bfbabe8b3	2026-12-05 11:04:52.496508+00
f3f29821-f274-4c18-aff3-f0a671b83a1f	ae405524-21d0-4d30-a1df-5c39160c4cbd	fe524082-267e-442a-9fb2-60412dd0949e	SMOKE-1	In	6	10	Purchase order receipt	DN-1	test.staff	a7bf26aa-085d-4c0d-9110-c8a3a3b212f6	2026-12-05 11:04:52.89343+00
322f1900-1f77-4ec1-8d0e-b57a259b89e8	3680c677-e37e-4769-b003-e38f8eb9f789	72411fd0-0acb-43db-9453-8fb64f228e89	SMOKE-1	In	4	4	Purchase order receipt	DN-1	test.staff	b7d67353-426c-4e32-8e83-99c54a12ab8d	2026-12-05 11:04:53.743506+00
7305ecf1-ce6b-4b74-ba8b-fb7a9489b990	3680c677-e37e-4769-b003-e38f8eb9f789	72411fd0-0acb-43db-9453-8fb64f228e89	SMOKE-1	In	6	10	Purchase order receipt	DN-1	test.staff	ded30778-2002-4edf-ab06-0f93e374d470	2026-12-05 11:04:53.918834+00
655c23a7-cea4-4cfb-a2c9-ec7750b2e486	64d111ed-7498-4e86-b9ac-06ee9a3d1ed3	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-13165F	In	10	10	alert test	\N	test.manager	a8cb3239-1070-427a-9a66-b0d4e8d0b4fe	2026-12-05 11:28:50.396331+00
084a3828-59e6-4f5f-bccf-d240ad52d502	64d111ed-7498-4e86-b9ac-06ee9a3d1ed3	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-13165F	Out	-7	3	alert test	\N	test.manager	b85106ff-fb85-42e9-b8a4-8a8ffc89fffe	2026-12-05 11:28:55.688764+00
66551499-ec5d-4852-88dd-5767135dde4c	64d111ed-7498-4e86-b9ac-06ee9a3d1ed3	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-13165F	Out	-1	2	alert test	\N	test.manager	b836bf69-8bd2-43b8-93cb-69b38cb9b1d6	2026-12-05 11:28:57.826758+00
76b627ba-4779-4a79-b8f4-1ce30bdfc354	64d111ed-7498-4e86-b9ac-06ee9a3d1ed3	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-13165F	In	10	12	alert test	\N	test.manager	57d53e87-2fb0-44aa-93b6-dc8c681ccfc5	2026-12-05 11:28:59.957806+00
1d608641-23f2-4a4c-879e-6119ff86fb0c	be0130fd-ec83-47b1-82e5-88ab74ca9a1b	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-A8095E	In	10	10	alert test	\N	test.manager	e0198d02-8be2-4d5d-b88b-f24dbd1eb33a	2026-12-05 11:31:33.707619+00
948c65f7-7624-44f8-9fc1-79e7f5e3e26b	be0130fd-ec83-47b1-82e5-88ab74ca9a1b	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-A8095E	Out	-7	3	alert test	\N	test.manager	c82604d1-ddf8-4be3-9974-423d6f77494c	2026-12-05 11:31:38.960825+00
d77fa987-80dd-4ec4-9216-699fc5b170c2	be0130fd-ec83-47b1-82e5-88ab74ca9a1b	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-A8095E	Out	-1	2	alert test	\N	test.manager	d9d909ae-a48c-4fa0-9d17-7b7af190838f	2026-12-05 11:31:39.995543+00
c8d9e482-d6c4-4259-b1eb-12bc52b335ca	be0130fd-ec83-47b1-82e5-88ab74ca9a1b	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-A8095E	In	10	12	alert test	\N	test.manager	9103f72b-b98a-42e8-a947-402156bcf1ca	2026-12-05 11:31:42.143202+00
5e0277a0-9a7b-4454-93b0-964926a44cee	5c05bbb7-e74d-4f0b-887b-92d21fea0af7	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-FDD3F2	In	10	10	alert test	\N	test.manager	f7e8f56a-bf14-4bd2-9a91-e420d81f4f13	2026-12-05 11:32:02.810662+00
710cea2f-f7aa-4484-a442-9af664d87cb3	5c05bbb7-e74d-4f0b-887b-92d21fea0af7	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-FDD3F2	Out	-7	3	alert test	\N	test.manager	09972ac5-b65d-4b9a-8243-98706d72f7ef	2026-12-05 11:32:07.844955+00
4d48fedc-92b1-4d11-967f-9e6ec0163fa9	5c05bbb7-e74d-4f0b-887b-92d21fea0af7	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-FDD3F2	Out	-1	2	alert test	\N	test.manager	723733c6-cfb1-4a04-93ce-0a3b0dd4619d	2026-12-05 11:32:09.938318+00
f80027f2-1dca-469a-b46a-604d45a2c915	5c05bbb7-e74d-4f0b-887b-92d21fea0af7	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-FDD3F2	In	10	12	alert test	\N	test.manager	51e84d72-b79a-4e61-8304-4225b870ff56	2026-12-05 11:32:12.072113+00
1ba369d1-cad0-4346-9cac-fed778fcea80	63a44c9a-f987-48bf-bc16-7a7c8fa588ed	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-F4DCB9	In	10	10	alert test	\N	test.manager	7af417c3-ab2b-4704-bb30-5a36a37a9364	2026-12-05 11:32:42.160168+00
1a7f15a9-c1ed-4c24-aeba-150ca93d2cdf	63a44c9a-f987-48bf-bc16-7a7c8fa588ed	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-F4DCB9	Out	-7	3	alert test	\N	test.manager	ec411e87-ef01-4c0f-93f9-e8eb82d3fce2	2026-12-05 11:32:47.221251+00
b79b7079-b538-4c9c-a13e-9dd18494dec3	63a44c9a-f987-48bf-bc16-7a7c8fa588ed	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-F4DCB9	Out	-1	2	alert test	\N	test.manager	3adc6c0c-24e0-4c78-b47d-e70729ccb25d	2026-12-05 11:32:48.287598+00
8547b654-ba2b-4da5-bf33-ca2149f329f3	63a44c9a-f987-48bf-bc16-7a7c8fa588ed	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-F4DCB9	In	10	12	alert test	\N	test.manager	f64c5990-ecbc-4bb2-b92b-10f2c7f32d44	2026-12-05 11:32:50.4317+00
3c8203c4-a94e-4b90-a024-a9f14c9d6c55	0d784237-ca2d-4adb-96ce-d55c659ae084	80606210-33bd-4c49-85dd-6c6dc9063eb9	DOCK-7	In	8	8	alert test	\N	test.manager	03d9dd86-7a17-4470-96e2-a85cf1dadce4	2026-12-05 11:33:26.316643+00
35ffba66-468f-41ec-a150-c0bfba28e39d	0d784237-ca2d-4adb-96ce-d55c659ae084	80606210-33bd-4c49-85dd-6c6dc9063eb9	DOCK-7	Out	-5	3	alert test	\N	test.manager	d3e408aa-0684-4d37-9edf-40dca63cead0	2026-12-05 11:33:26.342731+00
a2eb5dce-bb7c-44a1-b353-7a7230243e03	b341d533-1a8f-4cd3-b519-900add259da1	deb71f18-a640-47d9-8baf-690d688a06cd	SMOKE-1	In	4	4	Purchase order receipt	DN-1	test.staff	b0e528e8-8834-4176-82aa-d10a18471dc2	2026-12-05 11:35:13.567921+00
2d5ce4d1-f417-44a4-8534-2ae0c3a2aab9	b341d533-1a8f-4cd3-b519-900add259da1	deb71f18-a640-47d9-8baf-690d688a06cd	SMOKE-1	In	6	10	Purchase order receipt	DN-1	test.staff	dd269632-893d-4191-8ca8-db6fa6581f9a	2026-12-05 11:35:13.696953+00
\.

\echo Seeding supplier_db
\connect supplier_db
SET session_replication_role = replica;
COPY public.supplier_products ("SupplierId", "ProductId", "LinkedAt") FROM stdin;
e06a2c88-e9d6-48f8-a4db-874258b5f66a	3eadc5fb-7095-4a63-8ec8-a52577362a6e	2026-12-04 20:59:49.542167+00
ed402357-3c6b-464c-9a00-d4ecdc8acb5a	551e7341-1dac-4435-85ac-a0cd2a78411c	2026-12-04 20:59:56.491995+00
5ae15352-9b1b-4da6-96c0-c568efd1cdf7	663459a1-27ec-4fef-94cf-1885bd4a063e	2026-12-04 20:59:57.593494+00
1ecfa8c0-59e1-490b-a4aa-7fd6c505bba4	80606210-33bd-4c49-85dd-6c6dc9063eb9	2026-12-04 21:19:06.921528+00
71966beb-4040-4006-959f-17d5c2c93ce3	fe524082-267e-442a-9fb2-60412dd0949e	2026-12-05 11:04:51.721438+00
0b4d632c-7ba2-4b4f-9992-674f729c373b	72411fd0-0acb-43db-9453-8fb64f228e89	2026-12-05 11:04:53.479799+00
9e38bb97-293e-4427-a2f7-704e84354e4b	deb71f18-a640-47d9-8baf-690d688a06cd	2026-12-05 11:35:13.409432+00
\.

COPY public.suppliers ("Id", "Name", "ContactName", "Email", "Phone", "Address", "IsActive", "CreatedBy", "UpdatedBy", "CreatedAt", "UpdatedAt") FROM stdin;
e06a2c88-e9d6-48f8-a4db-874258b5f66a	Smoke Supplies	\N	a@b.test	+20 1	\N	t	test.manager	test.manager	2026-12-04 20:59:48.547615+00	2026-12-04 20:59:48.547615+00
ed402357-3c6b-464c-9a00-d4ecdc8acb5a	Smoke Supplies	\N	a@b.test	+20 1	\N	t	test.manager	test.manager	2026-12-04 20:59:56.397123+00	2026-12-04 20:59:56.397123+00
5ae15352-9b1b-4da6-96c0-c568efd1cdf7	Smoke Supplies	\N	a@b.test	+20 1	\N	t	test.manager	test.manager	2026-12-04 20:59:57.49863+00	2026-12-04 20:59:57.49863+00
1ecfa8c0-59e1-490b-a4aa-7fd6c505bba4	Nile Hardware	Omar Hassan	orders@nile.test	+20 2 1234 5678	\N	t	test.manager	test.manager	2026-12-04 21:18:58.26938+00	2026-12-04 21:18:58.26938+00
42542eeb-cc12-48ad-93b1-6858fc6fb950	Login Check Supplier	\N	\N	\N	\N	f	test.manager	test.manager	2026-12-04 22:08:03.131311+00	2026-12-04 22:08:03.325398+00
71966beb-4040-4006-959f-17d5c2c93ce3	Smoke Supplies	\N	a@b.test	+20 1	\N	t	test.manager	test.manager	2026-12-05 11:04:50.918797+00	2026-12-05 11:04:50.918797+00
0b4d632c-7ba2-4b4f-9992-674f729c373b	Smoke Supplies	\N	a@b.test	+20 1	\N	t	test.manager	test.manager	2026-12-05 11:04:53.417112+00	2026-12-05 11:04:53.417112+00
9e38bb97-293e-4427-a2f7-704e84354e4b	Smoke Supplies	\N	a@b.test	+20 1	\N	t	test.manager	test.manager	2026-12-05 11:35:13.217919+00	2026-12-05 11:35:13.217919+00
\.

\echo Seeding procurement_db
\connect procurement_db
SET session_replication_role = replica;
COPY public.goods_receipt_lines (id, receipt_id, order_line_id, product_id, quantity, applied) FROM stdin;
c3525020-121c-47e4-a9a6-d378968c8998	bcdf8b2a-bf45-41a7-94ef-837c94f99113	150f734a-3f27-4478-8fc9-e41af2acbdd9	3eadc5fb-7095-4a63-8ec8-a52577362a6e	4	t
f8bc939b-d469-4a15-a77a-d6f8ba03521d	2b581fc1-f7c7-46ad-9bcf-858e611fcec3	4152046d-8b57-47e5-b254-f3160f966900	551e7341-1dac-4435-85ac-a0cd2a78411c	4	t
aa77d831-cfbb-44ea-adf5-fc07dbee0d74	3aec5f9e-fbe5-4eae-8923-c7670a8ada86	4152046d-8b57-47e5-b254-f3160f966900	551e7341-1dac-4435-85ac-a0cd2a78411c	6	t
179e298d-e41c-4ac1-bde6-4e137298fb92	0435ccdb-0c31-4005-a6fc-beb572d22c57	38917111-1bc5-47bc-92d6-b1ba838d4ab1	663459a1-27ec-4fef-94cf-1885bd4a063e	4	t
a293ff9e-da65-4a3b-a57f-340bf6489b17	fc11b4d4-9398-4dc4-b9b5-1e9b3e31129d	38917111-1bc5-47bc-92d6-b1ba838d4ab1	663459a1-27ec-4fef-94cf-1885bd4a063e	6	t
bde42f0a-a17d-4b3f-b6e3-ee362d7ad785	42030e61-4373-4c88-93a2-dc217e455287	3dfe4dd2-4d63-4450-b89d-653ca5f6e34a	663459a1-27ec-4fef-94cf-1885bd4a063e	5	t
c847cd7a-da90-4a5b-9a6c-ca0464c905ef	ebab19d3-a473-4bfd-8010-8eeac7d84725	9299d8d8-634c-48c0-aacc-77f71ddeb22d	80606210-33bd-4c49-85dd-6c6dc9063eb9	12	t
4a2f04b1-766c-4a80-8a2b-277b9f1588ac	94ad76aa-22a2-45af-b280-c51ec345563b	e2b57805-65ee-4f36-a211-02c36284dda6	fe524082-267e-442a-9fb2-60412dd0949e	4	t
8976fe6a-6794-4d6c-8c71-19d0dba9e401	e676d9ad-5268-40bc-b60c-4cfa36b9e366	e2b57805-65ee-4f36-a211-02c36284dda6	fe524082-267e-442a-9fb2-60412dd0949e	6	t
8008e1fc-6a90-4a92-9c66-3b46701854cc	319503c4-badf-457b-b588-44706d18723d	cebb365e-6ad2-4b7d-b8af-89dd9a8b50d1	72411fd0-0acb-43db-9453-8fb64f228e89	4	t
d07af0e6-5ae0-4976-a0ad-cb4a20eae11f	7f609539-3925-4913-8bf9-9c189b36fe76	cebb365e-6ad2-4b7d-b8af-89dd9a8b50d1	72411fd0-0acb-43db-9453-8fb64f228e89	6	t
ab2f8914-59b5-4b70-a39a-d2b4de8c1bea	61efc07e-e73e-480a-85ce-5719f32d66cb	ef78ff89-bb55-4fb3-8ed1-b5cb3793f692	deb71f18-a640-47d9-8baf-690d688a06cd	4	t
c17d95b6-adc8-44a7-9d87-5a168cc86287	feeae68e-689c-4170-8b3d-029bf24f80d6	ef78ff89-bb55-4fb3-8ed1-b5cb3793f692	deb71f18-a640-47d9-8baf-690d688a06cd	6	t
\.

COPY public.goods_receipts (id, order_id, receipt_key, location, reference, received_by, received_at, status, last_error, version) FROM stdin;
bcdf8b2a-bf45-41a7-94ef-837c94f99113	7729664e-bae2-480f-a2dc-bd1f435daee6	smoke-1	SMOKE-1	DN-1	test.staff	2026-12-04 20:59:50.131963+00	Applied	\N	2
2b581fc1-f7c7-46ad-9bcf-858e611fcec3	6c5fbf81-aea2-4371-8dbb-fc278afe7378	smoke-1	SMOKE-1	DN-1	test.staff	2026-12-04 20:59:56.652768+00	Applied	\N	2
3aec5f9e-fbe5-4eae-8923-c7670a8ada86	6c5fbf81-aea2-4371-8dbb-fc278afe7378	smoke-3	SMOKE-1	DN-1	test.staff	2026-12-04 20:59:56.905076+00	Applied	\N	2
0435ccdb-0c31-4005-a6fc-beb572d22c57	b7d7f968-cd6c-4c4d-9c2e-cca90757e7b1	smoke-1	SMOKE-1	DN-1	test.staff	2026-12-04 20:59:57.804599+00	Applied	\N	2
fc11b4d4-9398-4dc4-b9b5-1e9b3e31129d	b7d7f968-cd6c-4c4d-9c2e-cca90757e7b1	smoke-3	SMOKE-1	DN-1	test.staff	2026-12-04 20:59:57.970717+00	Applied	\N	2
42030e61-4373-4c88-93a2-dc217e455287	bdaee0e1-dde8-418d-a496-d59c1a3aea55	outage-1	SMOKE-1	\N	test.staff	2026-12-04 21:00:02.465262+00	Applied	\N	3
ebab19d3-a473-4bfd-8010-8eeac7d84725	a10cbddd-da22-4a21-ad2d-dd207cf79603	e39e65ba-292a-4c7c-b2df-67a17e89c772	A-01	DN-7781	test.manager	2026-12-04 21:19:50.343272+00	Applied	\N	3
94ad76aa-22a2-45af-b280-c51ec345563b	2728d5d5-1465-4395-9d7a-0b6d5afa46fb	smoke-1	SMOKE-1	DN-1	test.staff	2026-12-05 11:04:52.218531+00	Applied	\N	2
e676d9ad-5268-40bc-b60c-4cfa36b9e366	2728d5d5-1465-4395-9d7a-0b6d5afa46fb	smoke-3	SMOKE-1	DN-1	test.staff	2026-12-05 11:04:52.869032+00	Applied	\N	2
319503c4-badf-457b-b588-44706d18723d	5622f56e-3670-404a-b4ee-3041315ac9dd	smoke-1	SMOKE-1	DN-1	test.staff	2026-12-05 11:04:53.704684+00	Applied	\N	2
7f609539-3925-4913-8bf9-9c189b36fe76	5622f56e-3670-404a-b4ee-3041315ac9dd	smoke-3	SMOKE-1	DN-1	test.staff	2026-12-05 11:04:53.89488+00	Applied	\N	2
61efc07e-e73e-480a-85ce-5719f32d66cb	b50d01ab-727a-44bc-8f12-47013993fe2d	smoke-1	SMOKE-1	DN-1	test.staff	2026-12-05 11:35:13.551067+00	Applied	\N	2
feeae68e-689c-4170-8b3d-029bf24f80d6	b50d01ab-727a-44bc-8f12-47013993fe2d	smoke-3	SMOKE-1	DN-1	test.staff	2026-12-05 11:35:13.684234+00	Applied	\N	2
\.

COPY public.purchase_order_lines (id, order_id, line_no, product_id, quantity_ordered, quantity_received) FROM stdin;
150f734a-3f27-4478-8fc9-e41af2acbdd9	7729664e-bae2-480f-a2dc-bd1f435daee6	1	3eadc5fb-7095-4a63-8ec8-a52577362a6e	10	4
4152046d-8b57-47e5-b254-f3160f966900	6c5fbf81-aea2-4371-8dbb-fc278afe7378	1	551e7341-1dac-4435-85ac-a0cd2a78411c	10	10
a2209e94-fca7-46ac-88ca-9a91610dc8fa	25dc2d41-7b32-4310-bd12-94a70f05c10a	1	551e7341-1dac-4435-85ac-a0cd2a78411c	5	0
38917111-1bc5-47bc-92d6-b1ba838d4ab1	b7d7f968-cd6c-4c4d-9c2e-cca90757e7b1	1	663459a1-27ec-4fef-94cf-1885bd4a063e	10	10
3dfe4dd2-4d63-4450-b89d-653ca5f6e34a	bdaee0e1-dde8-418d-a496-d59c1a3aea55	1	663459a1-27ec-4fef-94cf-1885bd4a063e	5	5
aa555c97-ff95-4973-a7ce-42e0f94f9990	a10cbddd-da22-4a21-ad2d-dd207cf79603	2	3eadc5fb-7095-4a63-8ec8-a52577362a6e	5	0
9299d8d8-634c-48c0-aacc-77f71ddeb22d	a10cbddd-da22-4a21-ad2d-dd207cf79603	1	80606210-33bd-4c49-85dd-6c6dc9063eb9	20	12
e2b57805-65ee-4f36-a211-02c36284dda6	2728d5d5-1465-4395-9d7a-0b6d5afa46fb	1	fe524082-267e-442a-9fb2-60412dd0949e	10	10
457bbec0-8b4d-4325-85fe-422bba083ee7	9fb4d9d5-a588-464a-93d7-f468d8169b2e	1	fe524082-267e-442a-9fb2-60412dd0949e	5	0
cebb365e-6ad2-4b7d-b8af-89dd9a8b50d1	5622f56e-3670-404a-b4ee-3041315ac9dd	1	72411fd0-0acb-43db-9453-8fb64f228e89	10	10
134b27e1-9b22-499c-9041-f0cbff6a73a7	04e6d629-80c0-4587-b643-228e08bc3123	1	72411fd0-0acb-43db-9453-8fb64f228e89	5	0
ef78ff89-bb55-4fb3-8ed1-b5cb3793f692	b50d01ab-727a-44bc-8f12-47013993fe2d	1	deb71f18-a640-47d9-8baf-690d688a06cd	10	10
d83a9dbe-9930-40bf-a950-19becbaf5d8b	1b9e8701-105b-4494-bbc8-9395d8e82266	1	deb71f18-a640-47d9-8baf-690d688a06cd	5	0
\.

COPY public.purchase_orders (id, supplier_id, status, notes, created_by, created_at, updated_at, approved_by, approved_at, version) FROM stdin;
5622f56e-3670-404a-b4ee-3041315ac9dd	0b4d632c-7ba2-4b4f-9992-674f729c373b	Completed	\N	test.manager	2026-12-05 11:04:53.513747+00	2026-12-05 11:04:53.928977+00	test.manager	2026-12-05 11:04:53.645005+00	7
7729664e-bae2-480f-a2dc-bd1f435daee6	e06a2c88-e9d6-48f8-a4db-874258b5f66a	PartiallyReceived	\N	test.manager	2026-12-04 20:59:49.783751+00	2026-12-04 20:59:50.762881+00	test.manager	2026-12-04 20:59:50.020263+00	5
04e6d629-80c0-4587-b643-228e08bc3123	0b4d632c-7ba2-4b4f-9992-674f729c373b	Approved	\N	test.manager	2026-12-05 11:04:54.035088+00	2026-12-05 11:04:54.085831+00	test.manager	2026-12-05 11:04:54.085831+00	3
6c5fbf81-aea2-4371-8dbb-fc278afe7378	ed402357-3c6b-464c-9a00-d4ecdc8acb5a	Completed	\N	test.manager	2026-12-04 20:59:56.543447+00	2026-12-04 20:59:56.934129+00	test.manager	2026-12-04 20:59:56.626308+00	7
25dc2d41-7b32-4310-bd12-94a70f05c10a	ed402357-3c6b-464c-9a00-d4ecdc8acb5a	Approved	\N	test.manager	2026-12-04 20:59:57.082199+00	2026-12-04 20:59:57.140883+00	test.manager	2026-12-04 20:59:57.140884+00	3
b7d7f968-cd6c-4c4d-9c2e-cca90757e7b1	5ae15352-9b1b-4da6-96c0-c568efd1cdf7	Completed	\N	test.manager	2026-12-04 20:59:57.656495+00	2026-12-04 20:59:57.992407+00	test.manager	2026-12-04 20:59:57.785798+00	7
bdaee0e1-dde8-418d-a496-d59c1a3aea55	5ae15352-9b1b-4da6-96c0-c568efd1cdf7	Completed	\N	test.manager	2026-12-04 20:59:58.049398+00	2026-12-04 21:00:25.895919+00	test.manager	2026-12-04 20:59:58.106429+00	5
b50d01ab-727a-44bc-8f12-47013993fe2d	9e38bb97-293e-4427-a2f7-704e84354e4b	Completed	\N	test.manager	2026-12-05 11:35:13.457247+00	2026-12-05 11:35:13.703176+00	test.manager	2026-12-05 11:35:13.520577+00	7
a10cbddd-da22-4a21-ad2d-dd207cf79603	1ecfa8c0-59e1-490b-a4aa-7fd6c505bba4	PartiallyReceived	\N	test.manager	2026-12-04 21:19:31.657206+00	2026-12-04 21:20:16.438371+00	test.manager	2026-12-04 21:19:39.736655+00	5
2728d5d5-1465-4395-9d7a-0b6d5afa46fb	71966beb-4040-4006-959f-17d5c2c93ce3	Completed	\N	test.manager	2026-12-05 11:04:51.936889+00	2026-12-05 11:04:52.907386+00	test.manager	2026-12-05 11:04:52.123097+00	7
1b9e8701-105b-4494-bbc8-9395d8e82266	9e38bb97-293e-4427-a2f7-704e84354e4b	Approved	\N	test.manager	2026-12-05 11:35:13.77028+00	2026-12-05 11:35:13.816203+00	test.manager	2026-12-05 11:35:13.816204+00	3
9fb4d9d5-a588-464a-93d7-f468d8169b2e	71966beb-4040-4006-959f-17d5c2c93ce3	Approved	\N	test.manager	2026-12-05 11:04:53.017271+00	2026-12-05 11:04:53.065755+00	test.manager	2026-12-05 11:04:53.065756+00	3
\.

\echo Seeding notification_db
\connect notification_db
SET session_replication_role = replica;
COPY public.alerts ("Id", "StockItemId", "ProductId", "Location", "CurrentQuantity", "Threshold", "Status", "CreatedAt", "UpdatedAt", "AcknowledgedAt", "AcknowledgedBy", "ResolvedAt", "LastEventAt") FROM stdin;
683e4eac-f5a2-4f11-9112-d68242ed17aa	64d111ed-7498-4e86-b9ac-06ee9a3d1ed3	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-13165F	12	5	Resolved	2026-12-05 11:28:57.406634+00	2026-12-05 11:29:01.442328+00	2026-12-05 11:28:59.916554+00	test.staff	2026-12-05 11:29:01.442328+00	2026-12-05 11:28:59.957894+00
ee2c13cf-20e0-4cb5-9964-035b1704b64c	be0130fd-ec83-47b1-82e5-88ab74ca9a1b	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-A8095E	12	5	Resolved	2026-12-05 11:31:39.630062+00	2026-12-05 11:31:43.676485+00	2026-12-05 11:31:42.089228+00	test.staff	2026-12-05 11:31:43.676485+00	2026-12-05 11:31:42.143302+00
ae0f3f57-10c9-45bf-8a6b-92dee61bcd6d	5c05bbb7-e74d-4f0b-887b-92d21fea0af7	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-FDD3F2	12	5	Resolved	2026-12-05 11:32:09.747939+00	2026-12-05 11:32:13.785543+00	2026-12-05 11:32:12.024181+00	test.staff	2026-12-05 11:32:13.785543+00	2026-12-05 11:32:12.072196+00
bfcecc71-0c2c-4c4c-9b8d-a62a339e9852	63a44c9a-f987-48bf-bc16-7a7c8fa588ed	80606210-33bd-4c49-85dd-6c6dc9063eb9	NTF-F4DCB9	12	5	Resolved	2026-12-05 11:32:47.848563+00	2026-12-05 11:32:51.900902+00	2026-12-05 11:32:50.380545+00	test.staff	2026-12-05 11:32:51.900902+00	2026-12-05 11:32:50.431765+00
ad7ba7c2-2781-48fa-b0de-7ae4dc2fa9ab	0d784237-ca2d-4adb-96ce-d55c659ae084	80606210-33bd-4c49-85dd-6c6dc9063eb9	DOCK-7	3	6	Acknowledged	2026-12-05 11:33:31.001082+00	2026-12-05 11:34:04.811182+00	2026-12-05 11:34:04.811182+00	test.manager	\N	2026-12-05 11:33:26.342788+00
\.

COPY public.processed_events ("EventId", "EventType", "ProcessedAt") FROM stdin;
d9cb3a24-00db-404a-9c16-f0951a45a114	inventory.stock-changed	2026-12-05 11:28:51.469044+00
e45bb6a2-5595-4011-9f5c-e1e44c30fb5c	inventory.stock-changed	2026-12-05 11:28:57.406634+00
381f6081-4792-4a03-98e4-148933b5ec3f	inventory.stock-changed	2026-12-05 11:28:59.427101+00
218879dc-9eca-47d5-8d87-24e8814ab0b1	inventory.stock-changed	2026-12-05 11:29:01.442328+00
d9d21cc6-cc4d-47f7-8d73-b35afc3b6555	inventory.stock-changed	2026-12-05 11:31:35.606013+00
3395bbc2-45a4-4c00-8f52-af90ba3e148b	inventory.stock-changed	2026-12-05 11:31:39.630062+00
0f149262-2884-4bb2-aa89-6fefd7838453	inventory.stock-changed	2026-12-05 11:31:41.65383+00
8d5d2110-e184-4ea0-ac0b-771858b25e07	inventory.stock-changed	2026-12-05 11:31:43.676485+00
cb0faeae-b492-412c-914a-d148fa235a46	inventory.stock-changed	2026-12-05 11:32:03.71974+00
9f43058f-e82c-45eb-b7d8-fe8f063bbe7a	inventory.stock-changed	2026-12-05 11:32:09.747939+00
4b96dcdd-6cba-4d3c-8c26-c658e569f8a6	inventory.stock-changed	2026-12-05 11:32:11.761657+00
c3eb522a-2545-4141-864f-dbb75620c652	inventory.stock-changed	2026-12-05 11:32:13.785543+00
ae19aae1-c4d6-4783-a751-9df0574981a6	inventory.stock-changed	2026-12-05 11:32:43.830675+00
489a6fce-821a-4ba3-b10a-60d62294e452	inventory.stock-changed	2026-12-05 11:32:47.848563+00
90610cf4-0e1d-445e-acf0-cca1c7cbcbd1	inventory.stock-changed	2026-12-05 11:32:49.86995+00
fc48ec4a-2206-4d55-b587-d0d11bc228a3	inventory.stock-changed	2026-12-05 11:32:51.900902+00
98869e04-eaec-40ed-bf3b-92c5a86bc01b	inventory.stock-changed	2026-12-05 11:33:30.838382+00
05c33dab-674c-4000-800a-9fcb6a503862	inventory.stock-changed	2026-12-05 11:33:31.001082+00
323a237b-c5b0-4a33-be7e-dd97d13774a6	inventory.stock-changed	2026-12-05 11:35:14.067829+00
a64b3e5e-0481-4778-9a7b-b32a6b48f74e	inventory.stock-changed	2026-12-05 11:35:14.076902+00
\.
