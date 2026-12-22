import {idleLimit} from "./devices.mjs";
import {retentionDays} from "./analytics.mjs";
import {WorkerEntrypoint} from "cloudflare:workers";
import {createApi} from "./api.mjs";
import {recordSubscription} from "./subscriptions.mjs";

export default {
  fetch:createApi(),
  async scheduled(_event, env) {
    await env.DB.prepare("DELETE FROM device_sessions WHERE seen<=?").bind(Date.now()-idleLimit).run();
    await env.DB.prepare("DELETE FROM daily_activity WHERE day<=?").bind(Math.floor(Date.now()/86400000)-retentionDays).run();
    await env.DB.prepare("DELETE FROM admin_sessions WHERE expires<=?").bind(Date.now()).run();
    await env.DB.prepare("DELETE FROM team_invitations WHERE expires_at<=?").bind(Date.now()).run();
    await env.DB.prepare("DELETE FROM invite_mail_attempts WHERE attempted_at<=?").bind(Date.now()-86400000).run();
  }
};

// No HTTP endpoint. Bind only a trusted purchase-verification Worker to this entrypoint.
export class VerifiedBilling extends WorkerEntrypoint {
  async applySnapshot(event) {
    return recordSubscription(this.env.DB,event);
  }
}
