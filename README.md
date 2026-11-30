# PriceWise GeM

**Government Marketplace Price Intelligence Platform**: compares products on the Government e-Marketplace (GeM) with
equivalent products on Amazon India, Flipkart and other marketplaces, and reports indicative savings.

> PriceWise GeM is an independent academic project. It is not an official Government of India application and is not
> affiliated with GeM, Amazon or Flipkart. All prices in tests and examples are fictional.

The full specification is the Software Requirements Specification in [`docs/`](docs/).

## Status

This repository currently contains the **core engines** of the system, built and tested first because every other
feature depends on them being right.

| Component | State |
|---|---|
| Domain model (products, listings, matches, price history, alerts, users data) | Done |
| **Product matching engine** (SRS 4.7): normalisation, similarity, gating rules, confidence | Done, tested |
| **Price analysis** (SRS 4.8): final price, statistics, indicative savings, freshness | Done, tested |
| Web application, database, import, reports, assistant | Planned (see SRS Section 3.2 and Appendix A.7) |

## Solution layout

```
src/
  PriceWise.Domain        entities and enums
  PriceWise.Application   MatchingEngine, Normaliser, TextSimilarity, PriceAnalyzer (pure logic, no database)
tests/
  PriceWise.UnitTests     55 tests, including the worked examples of the SRS
docs/                     SRS report
```

## How matching works

`confidence = 0.35 x model + 0.15 x brand + 0.20 x title + 0.30 x specifications`, then gating rules cap it:

| Rule | Effect |
|---|---|
| G1 brands differ | capped at 30, rejected |
| G2 model numbers differ | capped at 40, rejected |
| G3 a critical specification or the condition differs | capped at 60, never auto-approved |
| G4 a critical specification known on one side only | allowed only with an exact model/identifier match |

A pair is **auto-approved** only at confidence of 85 or more with no G1 to G3 gate and either an exact model/identifier
match or the same brand with at least three equal critical specifications. A title that merely looks similar can never
approve a match. If one side has no model number, that component is left out and the remaining weights are re-normalised.

## How savings are calculated

`final price = unit price (with GST if not already included) x quantity + shipping`. Indicative savings are the GeM
final price minus the lowest final price on another marketplace. Listings with an unknown tax basis, out-of-stock
listings and listings in a different condition are shown but excluded from the statistics. Savings are always
**indicative**: they are not proof that a procurement would achieve that saving.

## Run the tests

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet test
```
