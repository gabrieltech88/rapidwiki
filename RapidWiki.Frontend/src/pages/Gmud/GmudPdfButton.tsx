import { Download } from "lucide-react";
import { useEffect, useRef, useState } from "react";

import { getOperationError } from "@/api/operationError";
import { useToast } from "@/contexts/ToastContext";
import { downloadGmudPdf } from "@/services/gmudService";

import { Button } from "@/design-system/Controls";

export function GmudPdfButton({ id }: { id: string }) {
    const notify = useToast();
    const activeRequest = useRef<AbortController | null>(null);
    const [exportando, setExportando] = useState(false);

    useEffect(() => () => activeRequest.current?.abort(), []);

    async function exportar() {
        if (activeRequest.current) return;

        const request = new AbortController();
        activeRequest.current = request;
        setExportando(true);
        try {
            await downloadGmudPdf(id, request.signal);
            if (!request.signal.aborted)
                notify({ type: "success", message: "PDF exportado com sucesso." });
        } catch (error) {
            const mensagem = getOperationError(error, "Não foi possível exportar o PDF da GMUD.");
            if (!request.signal.aborted && mensagem)
                notify({ type: "error", message: mensagem });
        } finally {
            activeRequest.current = null;
            if (!request.signal.aborted) setExportando(false);
        }
    }

    return (
        <Button onClick={exportar} loading={exportando}>
            {!exportando && <Download size={14} aria-hidden="true" />}
            {exportando ? "Exportando PDF…" : "Exportar PDF"}
        </Button>
    );
}
