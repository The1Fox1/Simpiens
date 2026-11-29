# Epic PLACES plan 3: The innkeeper's tavern

This is a working document (AGENTS.md, Documentation Protocol 6), written 2026-11-28 after the producer ran plan 2's build: "I ran the sim and noticed that no one entered the tavern but also realized we have no tavern owner and no tavern server." In a plain run the tavern never opens. Its hall stands from the start, but its bar waits for the player to build it and hire a keeper; every test where the tavern works used a scripted tavern player.
- **The producer's answers (2026-11-28):**
  - **"A resident innkeeper owns it":** the tavern is an innkeeper's business from day 1. The innkeeper runs it, keeps the takings, and pays the staff and the caravan's wholesale. The epic's P4.
  - **"A server brings orders":** patrons sit and order; a server carries the ale from the bar, or the stew from the kitchen, to their stool. The epic's P5.
- **The design** is the epic, [`docs/epics/epic-places.md`](../docs/epics/epic-places.md): its vocabulary's "business" (a building whose venue and stations a staff keeps), P1–P5, and plans 1 and 2's decisions. It supersedes plan 2's D9 and D13 for the tavern: the player no longer builds, staffs or profits from it. The epic's plans become four, and the look and the gate are plan 4.
- **This plan's decisions** (D1–D15) are defaults: the producer answers by exception.
- **Under way** at the producer's "Proceed with plan 3" (2026-11-29), with "once done with plan 3 write up plan 4".
- **Amended at the start** (D2, D4, D7, D9): reading the workshops, the business reuses what is there rather than building beside it, which halves the new mechanism.
  - Its till and shelf are a `TradeStallData`, the stall's own record, held by the business and never registered with the market, so crafting and the ledger work on it unchanged.
  - Its staff are the workshops' artisans, their contracts naming their employer.
  - Serving goes through the station's work action, with no new goal or planner fact.
- **Complexity:** Very Complex as a whole: a new kind of economic actor (a business with its own money and shelf, employing crawlers), a new piece of behaviour between two crawlers (ordering and serving), the save's raise, and a behaviour change in the base session, which now runs a tavern every night. It is split below so that every step is Basic or Possibly Complex; none needs supervision.
- **Branch:** `feat/places-stations`, after plan 2, unpushed. One PR for plans 2 and 3 (plan 2's tavern never ships alone: it never opens), as Epic LIFE-1's plans 2 and 3 were PR #29.
- **Estimate:** 8–12 agent days: the business 3, staff 2, service 3, the look 1, the DoD, the re-picks and the gate 2–3.
- **The producer's stops:** the go on this plan; the look at the tavern serving (after V.4); the merge.
- **The checks:**
  - golden unchanged through every step that only adds mechanism the base session doesn't use; the base session runs its tavern from B.2 on, so golden is re-recorded once, at M.1, with every scenario re-picked once;
  - the save's round trip for the business record (format 16); the ledger's conservation with the till in it;
  - `AnInnkeepersEvening` live on the real outpost with no player at all; the soak's bands re-measured, the producer's by exception.

## 0. What plan 2 hands over
- **The tavern hall** (`BuildingKind.TavernHall`) stands from the start on Floor 1. It holds the bar (4, Serve, an artisan), the kitchen (5, Craft, a cook) and the brew barrel (6, Craft, nobody), two tables and eight stools. Its venue (`venue.tavern`, ale, supper, dice) opens while its bar stands and is kept, within its hours.
- **The player runs it today:** builds the bar (200g), the kitchen (150g) and the barrel (100g); hires the keeper and the cook as artisans (wages from the stall's treasury); orders keep-stocked. Patrons buy ale and stew from the stall's stock as their spell begins (`RecreateIntentHandler`), paying the stall; `SimulationManager.Served` counts it.
- **The caravan** brings the tavern's ale and stew to the stall while a bar stands and nothing replaces them (`CaravanTerms.ForStation`, `ReplacedBy`), paid from the stall's treasury.
- **The ledger** checks conservation over the stall's treasury, the crawlers' purses, escrow and the ground (`EconomyLedger.ValidateConservation`).
- **The save:** format 15; the workshops' block holds each station's state and the artisans' contracts.

## 1. Decisions proposed (defaults; the producer answers by exception)
- **D1. What plan 3 delivers, and what it retires.**
  - **Delivers:** a business record; the innkeeper; the till and the tavern's own shelf; staff the innkeeper hires (a server, a cook); orders and service at the tables; the innkeeper building the kitchen and barrel from its till.
  - **Retires:** the player's tavern (building, hiring and ordering at the hall's stations, the tavern's takings in the treasury) and the scripted `TavernPlayer`. The scenarios that used it run with no player.
  - **The save's raise:** 15 to 16, for the business record. It is plan 1's deferred raise, though not yet for a building built on a lot.
- **D2. A business is a record** (`BusinessState`, `Simulation/Places/`, one per business building, saved in its own block): its building, its owner and its own account. The account is a `TradeStallData` (the stall's record): its treasury the till, its goods the shelf, never registered with the market, so the session's one stall stays the market. A `BusinessService` (`SimulationManager.Businesses`) owns the records, on the main thread. Its staff are the workshops' artisans (D7). Orders in flight are work in progress and aren't saved.
- **D3. The innkeeper.** At a session's start one resident is drawn to own the tavern, on its own salt, leaning to the sociable and the agreeable. It is the tavern's owner, not anyone's artisan: the player and the guild can't hire it while it owns.
  - Its work block is the tavern's hours, through the routine's shifts as an artisan's are. It keeps the bar as the keeper does today; a day off is its own.
  - When it dies or leaves, the business passes to its best-liked staff member, or else closes until the next morning's draw among residents.
- **D4. The till.**
  - **In:** patrons pay the till when they are served. **Out:** wages, paid at the caravan's visit as the patron's artisans are, and the caravan's wholesale for the tavern.
  - Once a day, at the end of the tavern's hours, the innkeeper takes what the till holds past a reserve into its own purse. The reserve is a few visits' wages and a restock.
  - The till starts with a seed. The ledger names it a faucet (`TavernSeed`) and holds the till among the holders it balances (`ValidateConservation` gains the tills).
- **D5. The tavern's own shelf.** Ale and stew leave the stall's goods.
  - The caravan supplies them to the tavern's shelf, paid from the till, while its barrel and kitchen don't work (plan 2's D7, moved from the stall to the tavern).
  - The kitchen and barrel draw their inputs, rations and herbs, from the tavern's shelf. The innkeeper buys them from the stall at opening, paying the stall's price for rations, and for herbs the stall's buy price and a margin. Those are two new flows between a till and a treasury.
- **D6. The hall's stations are the innkeeper's.** The bar stands from the start. The innkeeper builds the kitchen, then the barrel, from the till when it holds the price and the reserve, paid into the `Construction` sink as the player's builds are. They are ordered to keep the tavern's shelf stocked (plan 2's D6), and the keep levels read the tavern's shelf. The station window shows them as the innkeeper's: whose they are, the staff, the shelf. The player can't build there, hire or order.
- **D7. Staff the innkeeper hires are the workshops' artisans, their contracts naming their employer** (`ArtisanContract.Employer`: the patron, or the business's owner).
  - **Employer-led:** the crew group is led by the employer; wages come from the employer's account (the stall's treasury, or the till), with trust and thoughts toward the employer. Compliance is judged as for the patron's crews, by trust. A crew led by a crawler is never succeeded, and an owner complies with its own crew's order.
  - **The bar's crew is two** (`StationKindDefinition.Crew`): the keeper and the server. The innkeeper is the bar's keeper on a contract with itself, at no wage.
  - **Who:** a server, and a cook once the kitchen stands, among residents who trust the innkeeper and would take the wage. One role at a time, as today.
  - **Pay:** at the caravan's visit, from the till; a contract quits after its unpaid visits, as any artisan's.
  - **Hours:** the server works the tavern's hours, the cook the hours before and into the evening (plan 2's D13).
  - Your commands can't reach a business's stations or staff.
- **D8. Ordering.** A patron at a sitting spell that needs an item (ale, supper) orders as it sits: an order in the business's queue, holding the patron, the seat, the item and the tick. Its spell waits, seated, until the order is served.
  - Dice need no item and start at once.
  - A patron unserved after 20 game minutes leaves its seat with a thought (`WaitedUnserved`, mood -2 for 6 hours) and chooses again.
  - The order is refused if the tavern's shelf has none of the item; the patron chooses again (plan 2's behaviour when the stall had none).
- **D9. Serving, through the bar's work.** The business assigns the oldest order, on the main thread, to a crew member on shift at the bar: the server first, else the innkeeper. The assignment is copied to the crawler (`AgentState.Serve`, its context's `Serve`), as an artisan's station order is.
  - **The action:** `WorkStationAction` gives a crew member with an assignment a `ServeIntent`, carrying a path from the bar to the stool. The bar is the pass: the kitchen's stew goes onto the shelf, so everything is taken at the bar. No new goal or planner fact.
  - **The intent:** takes the item from the shelf into the server's hands (the carried marker shows it), walks to the stool and hands it over within reach.
  - **On delivery:** the patron pays the till, its spell starts, and `Served` is raised as today. A failed serve puts the order back in the queue.
- **D10. Open hours and kept.** The tavern opens within its hours while its bar is kept: the innkeeper, or the server on the innkeeper's day off, standing at the bar on shift (plan 2's rule, read from the business's staff instead of the workshops' artisans).
- **D11. Prices** are the innkeeper's, from the session's terms (ale 4g, stew 10g). Its own rule may change them later; nothing in this plan does.
- **D12. The player's words.**
  - Standings on every card: "Innkeeper of the Tavern Hall", "Server at the Tavern Hall", "Cook at the Tavern Hall".
  - The dossier's job line.
  - A tankard or a bowl shown carried on the server (the carried marker, by the item's art key).
- **D13. Who's who in the code.** The business reads the rows, never the kind, as the stations do: a building kind gains its business (`BuildingKindDefinition.Business`: the venue it opens, the stations it owns, the roles it hires). The tavern hall's row says "a tavern". The next business (a smithy, a shop) is a row.
- **D14. Behaviour changes everywhere.**
  - The base session runs a tavern from night one: residents spend their evenings and some gold there, and one or two of them work it.
  - Golden is re-recorded once, after the mechanism is in (M.1), and every scenario re-picked once.
  - The soak's bands are re-measured. The tavern profile becomes the default profile's tavern, and the stall's treasury loses the tavern's wholesale and takings.
- **D15. What waits.** A business's own pricing; a second business; the player trading with a business (selling it goods, investing in it) wait for later plans, the producer's call.

## 2. The milestones, phased

### P. The hand-over (half a day)
**Complexity:** Basic.
- [x] **P.1 The hand-over checked** [Basic: docs]
  - §0 against the branch's tip; any difference a finding (the epic's §7, F7 onward).
  - **Done:** §0 holds at 9ce38f08. One thing it doesn't say, which S.1 must handle: a station's crew is one group with one directive, so two staff at the bar on different shifts would set and clear each other's order (S.1 below).

### B. The business: its record, its owner, its money and its shelf (3 days)
**Complexity:** Possibly Complex: a new saved record and a new holder in the ledger; each step at most Possibly Complex.
- [x] **B.1 The business record and its save** (D2, D13) [Possibly Complex: saved state, the format's raise]
  - `BusinessState`, `BusinessService` and the building table's business column; the record in its own save block (format 16).
  - **The checks:** `BusinessValidator` (the record, the row); the round trip in `SessionCaptureValidator` and `SessionRestoreValidator`; the economy record sizes pinned. Golden unchanged: no map has a business until B.2.
  - **Done:** `BuildingKindDefinition.IsBusiness` (the tavern hall's row); `BusinessState` (its building, owner, account and profit day: 380 bytes, pinned); `BusinessService` (`SimulationManager.Businesses`, following the map; a business's stations and venue are those inside its building); `BusinessSave`, `SessionSave.Businesses`, format 16. The round trip is `SessionRestoreValidator`'s (the records are in the map's order, so the capture validator's order checks have nothing to add). Golden 3/3 unchanged; core 387/387 (the logging validator caught another test's line under `-parallel collections` and passes alone).
- [x] **B.2 The innkeeper** (D3) [Possibly Complex: a draw at spawn, a standing; the base session changes here]
  - The draw among residents on its own salt; the owner's standing and its hours; the hand-over on death or departure. Floor 1's tavern hall becomes a business.
  - **The checks:** `BusinessValidator` (the draw's lean, the hand-over); an owner is hired by nobody (`WorkshopRules`, `GuildRules`). Golden moves from here: re-recorded once at M.1.
  - **Done:** a business's hours on its row (`BuildingKindDefinition.BusinessHours`: the hall's the evening, 18:00–02:00; `IsBusiness` reads it). `BusinessService.DrawOwners` (residents who could take it, weighted 1 + 2 × sociability + loyalty, on `SimRandomSalt.Owner` by the business and the day), at the session's start (`SimulationManager.OpenBusinesses`, from the session host after the lairs) and at 06:00 for a business standing unowned. `Open`: the serving station raised free (`WorkshopService.Raise`), its owner its own hand on the business's hours, leading the crew. `OwnerLeaving`, from `ReleaseFromOutpost` before the groups let go: the staff member the owner liked best (warmth + trust) takes it and keeps its own station (`WorkshopService.HandOver`, `ArtisanContract.WithEmployer`); with nobody, the crew is disbanded and it closes. An owner is refused by the workshops (an artisan already) and the guild (works a station) through its own-hand contract. A probe of two days with no player: the bar kept 92–94% of the evening's ticks on three seeds, 5–7 served. Golden 0/3 and 15 scenarios moved, as planned, for M.1; the gate seeds' day holds on all 23; core otherwise green.
- [x] **B.3 The till and the ledger** (D4) [Possibly Complex: the ledger's conservation]
  - The till; the seed faucet; the daily profit into the innkeeper's purse; tills among the ledger's holders; every flow named.
  - **The checks:** `LedgerValidator`'s conservation with a till; `OutpostWatch` counts the tills.
  - **Done:** `BusinessTuning` (the session's `EconomyTuning.Business`: a 150g seed, a 120g reserve). The till's seed at a business's first opening (`BusinessState.Seeded`), a faucet named `BusinessSeed` (the plan's `TavernSeed`, named for any business); a business reopened keeps its till. `BusinessService.Tick` at the end of a business's hours, once a day (`ProfitDay`): `TakeProfit`, what's past the reserve into the owner's purse, a transfer in its own tally (`StallPayment.OwnerProfit`, `EconomyFlowTotals.OwnerProfits`, saved in `LedgerTotals` inside format 16: counted with the wages, it broke the guild's wage counts). `IEconomyLedger.ValidateConservation(stalls, agents, tills, ...)`; `OutpostWatch`, the soak and the live tests pass `Businesses.TotalTill` (`ISimulationManager.Businesses`). `BusinessValidator`'s till test; `TheLiveOutpostIsCapturedWhole` balances with the save's tills. Golden 0/3 and 17 scenarios moved, for M.1; the gate seeds' day holds.
- [x] **B.4 The tavern's shelf and its supply** (D5) [Possibly Complex: the economy's flows]
  - Ale and stew leave the stall's goods; the caravan supplies the tavern's shelf from the till; the innkeeper buys rations and herbs from the stall at opening.
  - **The checks:** `TavernMenuValidator` rewritten (the caravan to the tavern, the fallback, the purchases from the stall); the ledger balances.
  - **Done:** ale and stew leave the stall's table (role None), their terms' price the menu's (4g, 10g, D11). A business's shelf is laid out at its first opening: what its venue serves and its stations make, sold; what its stations make from, held (`BusinessService.LayOutShelf`). The caravan tops up what a business **sells**, from its till, for a station that stands and while nothing replaces it (`SupplyService.RestockBusinesses`; supplying everything the shelf held brought it rations: the validator caught it). At its opening the owner buys its ordered stations' inputs from the stall, needs summed over the stations first (`BuyInputs`). A business's stations draw on and stock its shelf (`WorkshopService.TryGetAccount`/`SetAccount`: work, the unworked barrel, inputs given back). The snapshot carries the shelves (`SharedWorldSnapshot.BusinessShelves`); leisure judges a business's venue by its shelf (`BusinessService.OfVenue`, pure on the map), and **until V.3 a patron still buys as its spell begins, from the shelf into the till** (`RecreateIntentHandler.PayTill`). `ISupplyHost`, `IIntentExecutionContext` and `ISpatialPartition` gain the businesses by default members. A probe of two days with no player: kept 92–94%, 5–7 served, the till paying its wholesale.
  - **F7, the hall's makes at today's prices:** a stew make costs a ration at the stall's 15g and a herb, for two stews at 10g; an ale batch two herbs for four ales at 4g. With D5's margin on herbs (50% of 6g) both lose; at the stall's buy price (the margin's default set to 0, `BusinessTuning.InputMarginPercent`) ale clears 4g a batch and stew loses 1g a make. The producer's call at the gate: stew at 12g, or a kitchen's make of 3.
  - Golden 0/3 and 14 scenarios moved, and the crafting soak's band on one seed of 40 (trust rose for 7 crawlers, 8 asked), for M.1 and C.1.

### S. Staff (2 days)
**Complexity:** Possibly Complex: contracts with a crawler's business as employer.
- [x] **S.1 Contracts with an employer** (D7, as amended) [Possibly Complex: the artisan's contract gains its employer, its wages from the employer's account]
  - `ArtisanContract.Employer` (the patron, or a business's owner); the crew led by the employer; wages from the employer's account at the caravan's visit, trust and thoughts toward the employer; the bar's crew of two (`StationKindDefinition.Crew`).
  - **A crew's order with more than one hand** (P.1): the crew's directive stands while any of its hands is on shift, and binds only a hand on shift (`ComplyDirectiveGoal` and the directive's judging read the hand's own station order).
  - **Compliance:** a crew led by a crawler is judged by trust, as the patron's; it is never succeeded; its leader complies with its own order.
  - **The checks:** `BusinessStaffValidator` (pay from the till, quitting, the crew of two, one role); `WorkshopValidator`'s existing checks unchanged for the patron's crews.
  - **Done:** `ArtisanContract.Employer` (default the patron; `ForPatron`, `EmployerId`, `OwnHand`); `StationKindDefinition.Crew` (the bar 2); `WorkshopService.Hire(..., employer)` and `CrewAt`. A crawler leads one group of a kind, so **a business's stations share one crew**, its owner's (`CrewFor`); an owner hired at its own station is that crew's leader already, at no wage, never paid, never quitting, and keeps leading when its contract ends. Wages from the employer's account (`IWorkshopHost.Businesses`, the till by the owner), trust, thoughts and the chronicle toward the employer; hiring judged by trust toward the employer. `GroupData.DirectiveBinds` (a crew's order binds only a hand on shift: the world state, `ComplyDirectiveGoal`, the directive's judging) and `IsEmployer` (a crew obeyed on trust, never succeeded); a leader's own order is `ComplianceUtility.OwnOrder`. The crews' orders are kept per crew in `TickShifts`. Golden 3/3 unchanged; core 388/388 (four tests sharing global state flaked under `-parallel collections` and pass alone).
- [x] **S.2 The innkeeper hires** (D7) [Possibly Complex: hiring read through the innkeeper's affinity]
  - A server at the start, a cook once the kitchen stands; the hiring rule; the stations' kept state read from the business's staff (D10).
  - **The checks:** `BusinessStaffValidator`; `VenueValidator`'s open-and-kept rule with business staff.
  - **Done:** `BusinessService.HireStaff`, once a game hour: for each open business whose owner is there and on its feet, the first of its stations that takes a hand and has room, the resident who likes the owner best among those who'd take the work at their asking wage, while the till holds a day's wages for the hand (`DaysWages`: the caravan pays four times a day; without it the till drains and the hand quits unpaid). Hours by `StaffHours`: the business's at the serving station (the server), one block earlier where it makes (`ShiftBlocks.Earlier`: the cook's 14:00–22:00). Kept by its server alone, the tavern opens (KeptMask counts any hand on shift at the bar; checked in `BusinessStaffValidator`). A probe of three days with no player: a server hired on day one between 11:00 and 17:00 on four seeds, at the bar 92–95% of its shift, no quits, 7–17 served.
  - **The day's rule:** an artisan's working block is its shifts (LIFE-1 plan 3), so a server keeps the evening and harvests nothing; `OutpostWatch` counts a shift worked at its station as the day's work, as it does a day off (`WorkedAShift`), or seed 1 failed on its server. The gate seeds' day holds on all 23.
- [x] **S.3 The innkeeper builds the kitchen and barrel** (D6) [Possibly Complex: a business's investment rule]
  - Built from the till when it holds the price and the reserve; ordered to keep the tavern's shelf stocked; the player's build, hire and order refused at a business's stations.
  - **The checks:** `UnworkedStationValidator` and `StationsValidator` against the tavern's shelf; `WorkshopValidator` (the refusals).
  - **Done:** `BusinessService.Invest`, once a game hour: the first of a business's stations that doesn't stand (the kitchen, then the barrel) built when the till holds its price and the reserve, into `Construction`; every station of its that makes ordered to keep its shelf stocked. `TakeProfit` saves toward the next build (the reserve and its price stay). `WorkshopRules.Check.Business`: the player can't build, hire, order, set the hours or wage of, or dismiss at a business (`WorkshopService.IsBusinessStation`, pure on the map); an owner hires only at its business; the business sets its staff's hours past the rule (`KeepHours`). `WorkshopValidator`'s tavern test rewritten: the player refused, the innkeeper keeping the counter.
  - **Two money changes, argued:** (1) **a business's staff are paid at its closing, once a day** (`WorkshopService.PayStaff`, from `BusinessService.Tick` before the takings; the caravan's visit pays only the patron's artisans), as the approved S.1 first had it ("pay at closing"); paid at every visit, four a day, a part-time server cost about 24g a day against about 24g of takings, and the till drained into unpaid quits. `DaysWages` is a closing's wage. (2) **The till's seed is 400g** (the reserve and the fit-out, the kitchen's 150g and the barrel's 100g), so its owner fits its hall out on day one; at 150g it could never save the 270g a kitchen and the reserve ask.
  - A probe of four days with no player: the kitchen at 07:00 and the barrel at 08:00 on day one, a server and a cook hired by the evening on four seeds; 3 ale batches and 0–2 stew makes, 5–10 ales and 4–9 suppers served; the till steady at 70–117g, never past the reserve (no takings). Stew is starved of rations at 15g (F7). Golden and the moved scenarios as before; the gate seeds' day holds.

### V. Service at the tables (3 days)
**Complexity:** Possibly Complex: two crawlers' work meeting at a seat; each step at most Possibly Complex.
- [x] **V.1 Ordering and waiting** (D8) [Possibly Complex: a spell that waits; cognition reads the order]
  - The patron's order on sitting; the spell waiting seated; the 20-minute patience and its thought (`WaitedUnserved`, a row in `ThoughtTable`); refused with an empty shelf.
  - **The checks:** `ServiceValidator` (an order queued, a spell waiting, patience run out, the thought); `ThoughtNamesTests`.
  - **Done:** `TableOrder` and `OrderState` (`Simulation/Places/`), held by `BusinessService` (`PlaceOrder`, `TryGetOrder`, `Withdraw`, `Consume`; `Expire` at twice a patron's patience for an order nobody withdrew), never saved. A patron at a business's table (`RecreateIntentHandler.Order`) orders as it sits, if its purse holds the price and the shelf holds one past what's ordered already, and waits seated; served, its spell begins; past `BusinessTuning.PatienceMinutes` (20) it gives up with `Thought.WaitedUnserved` (-2 for 6 hours). The stall's venue still sells as a spell begins; B.4's stopgap (paying the till as the spell begins) is gone. `ServiceValidator` (V.1's three tests); `RecreateValidator`'s supper moved to it. Until V.2, nobody serves: every order runs out. Validators 133/133 and the outpost's scenarios pass.
- [x] **V.2 The server's work** (D9) [Possibly Complex: a new intent and handler, issued by the business]
  - `ServeIntent` and its handler: to the bar or kitchen, the item taken from the shelf, carried to the stool; the business issuing it per order, the oldest first; the innkeeper serving with no server on shift.
  - **The checks:** `ServiceValidator` (the item taken and carried, the order cleared, the innkeeper's stand-in).
- [x] **V.3 Delivery** (D9) [Possibly Complex: payment and the spell's start]
  - Handed over: the patron pays the till, its spell starts, `Served` raised; a patron gone before delivery leaves the item to the shelf.
  - **The checks:** `ServiceValidator`; the ledger balances; `AnEveningAtTheTavern`'s seated checks hold.
  - **Done with V.2, in one commit:** the server's walk ends in the hand-over, so one without the other would serve nothing, or serve for free. `BusinessService.AssignOrders`, once a tick: the oldest waiting order to a hand on shift at the serving station who serves nothing yet, its server first, else its owner; an order whose hand went off shift or away back to waiting, an item in hand back to the shelf. The assignment rides on the hand's station order (`ServeOrder`, `StationOrder.WithServe`, set by the runtime each tick; no new context field). `WorkStationAction` gives a hand at the bar, or with the item in hand, a `ServeIntent` on a path to the seat; `WorkStationIntentHandler` ends at the bar when an order waits for it. `ServeIntentHandler`: `Take` at the bar (one off the shelf, the order carried; none, withdrawn), the carry, and within 1.5 units `Deliver`: the patron pays the till at the shelf's price through the ledger, the order served, `RecordServed`; the patron's handler then begins its spell. A patron gone before delivery, or unable to pay, leaves the item to the shelf. `CarriedBy` names what a hand carries, for the carried marker (L.1). `ServiceValidator` holds six tests. A probe of three days with no player: 9–13 orders on four seeds, nearly all served (mostly by the server), a mean wait of 3–5 game minutes, no waited-unserved thought held at the end.
- [x] **V.4 The look at service** [Possibly Complex: a page of captures; the producer's stop]
  - The server carrying to the tables, captured from the running client, published for the producer's look.
  - **Done:** [the look's page](https://claude.ai/artifact/WmZWRDriG63ak9a2jEm2e2), seed 5 with no player, day 2 at 22:28, both view modes, with the probe's service numbers. The first capture showed the ale as a round grey bundle, read as ore: an item's look now names its carried marker (`ItemLook.Carried`, a bundle by default), and ale and stew are carried in hand (`ItemShapes.MugInHand`, `BowlInHand`, 6x6). The art pins move with it, for M.1. Done after L.1 so the capture shows the tankard. Its default: the look passes; the producer may ask the tankard to read louder (its pewter is near the ore's slate top-down).

### L. The player's words and the look (1 day)
**Complexity:** Possibly Complex: Gum and art.
- [x] **L.1 Standings, the job line and the carried tankard** (D12) [Possibly Complex: words and a carried marker]
  - **The checks:** `InspectorTests`, the dossier's tests; `ArtCompletenessTests` for the carried item.
  - **Done:** the words are the rows' (`BuildingKindDefinition.OwnerWord`, "innkeeper"; `StationKindDefinition.HandWord`, "server", "cook", "smith", "distiller"). `JobTexts.Of` ("Innkeeper of the Tavern Hall", "Server at the Tavern Hall", "Cook at the Tavern Hall") stands in for the standing in the dossier's description and the technique tree's line; `JobTexts.Line` adds the wage a closing on the dossier's groups line (the patron's artisans keep "Workshop: artisan"). The carried marker shows an order in a hand's hands (`WorldViewFrame.CarriedOf`, from `BusinessService.CarriedBy`; ale and stew have their carried art from `ItemArt`). `TavernJobsTests` (client, on the real outpost): the innkeeper's and the server's words, and a hand seen carrying an ale or a stew. Client tests run: 29/29 of the touched classes; the renders wait for M.1.
- [x] **L.2 The station window as the business's** (D6) [Possibly Complex: Gum]
  - Whose station, its staff and the shelf; no build, hire or order.
  - **The checks:** `StationModelTests`, the station window's tests; renders.
  - **Done:** `StationModel.IsBusiness`; a business's station shows whose it is in its status ("The Tavern Hall's, its innkeeper Ama's"), and its staff (each with its word) and the business's shelf and till in its description; the build note says its owner builds it from its till; no candidates ("Its owner hires its staff."), no order ("Its owner keeps its shelf stocked."), and the window hides the hours and wage. No new Gum widget. `StationModelTests.ABusinesssStationIsItsOwners`; station model and window tests 10/10. The renders wait for M.1.

### D. The Definition of Done (1–2 days)
**Complexity:** Possibly Complex: live scenarios with nothing injected.
- [x] **D.1 `AnInnkeepersEvening`** [Possibly Complex: a live scenario, no player at all]
  - On the real outpost with no player: the tavern opens on night one; the innkeeper keeps the bar; a server is hired and carries orders to the tables; patrons are served and pay the till; wages are paid from the till; the innkeeper takes its profit; the ledger balances; a save mid-service loads and plays on.
- [x] **D.2 `ATavernMakesItsSupper` with no player** [Possibly Complex: a live scenario rewritten]
  - The innkeeper builds the kitchen and the barrel from its till, hires a cook; stew and ale made from the tavern's shelf are served; the caravan's wholesale stops for what is made.
- [x] **D.3 `AnEveningAtTheTavern` with no player** [Basic: a scenario rewritten]
  - Its checks as plan 2's (by the hall's door, on their own stools), with the innkeeper's tavern.
  - **Done, D.1–D.3 in one commit** (the scripted tavern player's retirement runs through all three): `TavernPlayer` deleted; the soak's tavern profile has no player (its checks on the innkeeper's tavern); `LifeOneTogether` runs without it. On seed 5 with no player: **D.1** the tavern open on night one (18:14), kept by its innkeeper, a server hired at 12:00 and carrying orders, 15 served for 96g, 33g of wages from the till, the innkeeper's takings taken twice (22g), the ledger balanced, a save made while an order was carried loading byte for byte and playing on six hours; **D.2** the kitchen and barrel built at 07:00 and 08:00 from the till (250g into Construction), its cook hired, 3 stew makes and 5 ale batches, 9 ales and 10 suppers in the evening, the caravan's wholesale stopped once both worked; **D.3** plan 2's checks hold (by the door, on their own stools), and the wants scenario.
  - **Two changes the scenarios found:** (1) the innkeeper's inputs are bought when its makers' hours begin (14:00), not at its opening: at 18:00 the caravan's visit, the same tick and first, had bought the stall's herbs away as exports, and the kitchen made no stew in four days. (2) **The reserve is 90g**, a few days' wages and a restock at closing pay (three days of two hands' wages, about 36g, and a visit's menu restock, 56g); at 120g the till never passed it in four days on four seeds, and no takings were taken (F8).
  - Golden and 24 seeded scenarios whose moments moved fail, for M.1.

### M. Re-recorded and re-picked (1 day)
**Complexity:** Possibly Complex: a behaviour change; re-picks.
- [ ] **M.1 Golden, the scenarios and the renders** [Possibly Complex]
  - Golden re-recorded once, in its own commit; every scenario whose moment moved re-picked once, in its own commit; the renders and picture pins in the pinned image, in their own commit.

### C. The gate and close-out (1–2 days)
**Complexity:** Possibly Complex: measuring.
- [ ] **C.1 The gate** [Possibly Complex: measuring]
  - **The tests:** every test, golden, the gate seeds' day, the client's tests in the pinned image.
  - **The soak:** every profile's band on the final build (the tavern now in every profile); the bands the producer's, by exception.
  - **Measurements:** the day (`MeasureACrawlersDay`) against plan 2's: leisure and the evening's company with a tavern open every night.
  - **Cost:** `PopulationScalingProbe` beside the branch's start.
- [ ] **C.2 Close-out** [Basic: written from lists this plan holds]
  - **The docs, in order:** the roadmap first; the epic's status, §0 (D1–D15), §4 and §7; `docs/places-model.md` (businesses); `AGENTS.md` (a business row; "Adding a business"); the focus file and `.agents/architecture_history.md`.
  - **Delete this plan.**
  - **Open the PR** for plans 2 and 3 into `main` at the producer's word.

## 3. Risks
- **The economy moves.** Residents' gold now goes into a till and an innkeeper's purse, not the stall's treasury. Every profile's soak and the guild's money may shift. The ledger must count tills from the first step that holds gold (B.3), and the bands are re-measured, not assumed.
- **A patron and a server must meet.** A seat claim (plan 1's F.6) holds the patron in place while it waits. The server walks to the seat's point, the same one the patron sits on, so the handler hands over within reach rather than on the point. `AnEveningAtTheTavern`'s checks keep watching seats.
- **Who owns, after the owner.** A dead or departed innkeeper passes the business on, or the tavern closes until the next draw. A save mid-hand-over must load (D.1's save).
- **One role at a time.** The innkeeper, its server and cook can't also be members or artisans. The guild's and workshops' hiring checks must ask the businesses too.
- **The base session changes from B.2.** Golden is red from B.2 to M.1. Each step says so, and the full suites are run at each step on the rest.

## 4. What this plan leaves
- **Plan 4** (PL5, PL6, PLG): decor and a place's beauty, the player's decor, a night tint with lamps, training dummies, "At the Tavern" in cards and the dossier, the floor list's buildings, the building window, and the epic's gate (`PlacesTogether`, now with the innkeeper's tavern).
- **Later:** a business's own pricing, a second business, the player trading with or investing in a business (D15); the build command for a lot (plan 2's D1).
