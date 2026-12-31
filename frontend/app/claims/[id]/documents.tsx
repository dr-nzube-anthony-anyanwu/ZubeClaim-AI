import { Files } from "../../../components/files";
import type { Claim } from "../../../lib/api-client";

export function Documents({ claim, canAdd, onChange }: { claim: Claim; canAdd: boolean; onChange: () => void }) {
  return <Files title="Documents" empty="No documents on this claim." path={`/claims/${claim.id}/documents`} files={claim.documents} canAdd={canAdd} onChange={onChange}
    hint="PDF, JPG or PNG, up to 10 MB. Use fictional documents only. Save your services before adding one." />;
}
