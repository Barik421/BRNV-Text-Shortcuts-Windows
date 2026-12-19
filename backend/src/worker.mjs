import {WorkerEntrypoint} from "cloudflare:workers";
import {createApi} from "./api.mjs";
import {recordSubscription} from "./subscriptions.mjs";

export default {fetch:createApi()};

// No HTTP endpoint. Bind only a trusted purchase-verification Worker to this entrypoint.
export class VerifiedBilling extends WorkerEntrypoint {
  async applySnapshot(event) {
    return recordSubscription(this.env.DB,event);
  }
}
