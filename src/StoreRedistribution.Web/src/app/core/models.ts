/** Data exchanged with the API and the planning settings the user can change. */

export interface StorePoint { id: number; x: number; y: number; lat: number; lon: number; }
export interface PlannerInfo { id: number; name: string; }
export interface Meta {
  city: string;
  stores: StorePoint[];
  dates: string[];
  planners: PlannerInfo[];
  pairs: number;
  historyRows: number;
  roadDistances: boolean;
}
export interface DayResult {
  demand: number; lostDemand: number; leftover: number; stockoutHours: number;
  trips: number; movedQuantity: number; transportCost: number; totalCost: number;
}
export interface TransferInfo {
  productId: number; quantity: number;
  destinationRiskBefore: number; destinationRiskAfter: number;
  sourceRiskBefore: number; sourceRiskAfter: number;
  destinationExpectedDemand: number; destinationSupply: number;
  sourceExpectedDemand: number; sourceSupply: number;
}
export interface Trip { from: number; to: number; approved: boolean; km: number; cost: number; quantity: number; transfers: TransferInfo[]; }
export interface StoreHours {
  id: number; products: number;
  outOfStockBase: number[]; outOfStockPlan: number[];
  lostBase: number[]; lostPlan: number[];
}
export interface DayData {
  date: string;
  planner: PlannerInfo;
  arrivalHour: number;
  hours: number[];
  baseline: DayResult;
  result: DayResult;
  trips: Trip[];
  stores: StoreHours[];
}
/** Model parameters the user may change (same names as the API query). */
export interface PlanParams {
  shortageCost: number; leftoverCost: number; tripFixedCost: number; tripCostPerKm: number; maxShare: number;
}
export const DEFAULT_PARAMS: PlanParams = { shortageCost: 1, leftoverCost: 0.3, tripFixedCost: 0.8, tripCostPerKm: 0.05, maxShare: 0.5 };
export const tripKey = (t: { from: number; to: number }) => `${t.from}-${t.to}`;

export interface UploadSummary {
  name: string; stores: number; products: number; pairs: number;
  historyDays: number; historyFrom: string; historyTo: string; planDays: string[];
  roadDistances: boolean; warnings: string[];
}

export interface CompareRow { id: number; name: string; result: DayResult; servedShare: number; planMs: number; }
