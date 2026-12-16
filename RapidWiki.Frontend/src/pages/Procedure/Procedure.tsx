import { getOperationError } from "@/api/operationError";
import { useEffect, useRef, useState } from "react";



import {

    ChevronRight,
    Download,

    LoaderCircle,

    Pencil,

    Trash2,

} from "lucide-react";



import {

    Link,

    useNavigate,

    useParams,

} from "react-router";



import { ProcedureContent } from "./ProcedureContent";

import {

    deleteProcedure,
    downloadProcedurePdf,

    getProcedureById,

} from "@/services/procedureService";



import { useToast } from "@/contexts/ToastContext";
import { useAuth } from "@/hooks/useAuth";



import type {

    ProcedureDetails,

    ProcedureStatusLabel,

} from "@/types/Procedure";



import styles from "./Procedure.module.css";





function getStatusClass(

    status: ProcedureStatusLabel

) {

    switch (status) {

        case "Publicado":

            return styles.statusPublished;



        case "Rascunho":

            return styles.statusDraft;



        default:

            return styles.statusDefault;

    }

}





interface ProcedureLoadState {

    procedureId?: string;

    procedure: ProcedureDetails | null;

    error: string;

}





export function Procedure() {

    const { procedureId } = useParams();



    const navigate = useNavigate();



    const { hasRole, can } = useAuth();





    const [

        loadState,

        setLoadState,

    ] = useState<ProcedureLoadState>({

        procedureId: undefined,

        procedure: null,

        error: "",

    });





    const [

        deleting,

        setDeleting,

    ] = useState(false);





    const notify = useToast();
    const [exporting, setExporting] = useState(false);
    const exportRequest = useRef<AbortController | null>(null);

    useEffect(() => () => exportRequest.current?.abort(), [procedureId]);

    const isCurrentProcedure =

        loadState.procedureId === procedureId;





    const loading =

        Boolean(procedureId) &&

        !isCurrentProcedure;





    const procedure =

        isCurrentProcedure

            ? loadState.procedure

            : null;





    const error =

        isCurrentProcedure

            ? loadState.error

            : "";





    const canEdit = can("procedimentos.consultar-edicao") &&
        can("procedimentos.atualizar") && (hasRole("Admin") || hasRole("Editor"));





    useEffect(() => {

        let ignore = false;





        async function loadProcedure() {

            if (!procedureId) {

                return;

            }





            try {

                const data =

                    await getProcedureById(

                        procedureId

                    );





                if (ignore) {

                    return;

                }





                setLoadState({

                    procedureId,

                    procedure: data,

                    error: "",

                });

            } catch (error) {

                console.error(

                    "Erro ao carregar procedimento:",

                    error

                );





                if (ignore) {

                    return;

                }





                setLoadState({

                    procedureId,

                    procedure: null,

                    error:

                        "Não foi possível carregar este procedimento.",

                });

            }

        }





        loadProcedure();





        return () => {

            ignore = true;

        };

    }, [procedureId]);





    async function handleExportPdf() {
        if (!procedure || exportRequest.current) return;

        const request = new AbortController();
        exportRequest.current = request;
        setExporting(true);

        try {
            await downloadProcedurePdf(procedure.id, request.signal);
            if (!request.signal.aborted) {
                notify({ type: "success", message: "PDF exportado com sucesso." });
            }
        } catch (error) {
            const message = getOperationError(error, "Não foi possível exportar o PDF.");
            if (!request.signal.aborted && message) {
                notify({ type: "error", message });
            }
        } finally {
            exportRequest.current = null;
            setExporting(false);
        }
    }

    async function handleDelete() {

        if (!procedure) {

            return;

        }





        const confirmed =

            window.confirm(

                `Deseja excluir o procedimento "${procedure.title}"? Essa ação também excluirá qualquer rascunho vinculado e não poderá ser desfeita.`

            );





        if (!confirmed) {

            return;

        }





        setDeleting(true);





        try {

            await deleteProcedure(

                procedure.id

            );



            notify({ type: "success", message: "Procedimento excluído com sucesso." });
            navigate("/");

        } catch (error) {
            const message = getOperationError(error, "Não foi possível excluir o procedimento.");
            if (message) notify({ type: "error", message });
        } finally {

            setDeleting(false);

        }

    }





    if (loading) {

        return (

            <div className={styles.loading}>

                <LoaderCircle

                    size={24}

                    className={

                        styles.loadingIcon

                    }

                />

            </div>

        );

    }





    if (

        !procedureId ||

        error ||

        !procedure

    ) {

        return (

            <div className={styles.notFound}>

                <h2>

                    Procedimento não encontrado

                </h2>



                <p>

                    {error ||

                        "O procedimento solicitado não existe ou você não possui acesso a ele."}

                </p>



                <Link to="/">

                    Voltar para o início

                </Link>

            </div>

        );

    }





    const primaryDepartment =

        procedure.departments[0];





    return (

        <article className={styles.page}>

            <style>

                {`

                    :root {

                        --tt-color-highlight-yellow: #FEF08A;

                        --tt-color-highlight-green: #BBF7D0;

                        --tt-color-highlight-blue: #BFDBFE;

                        --tt-color-highlight-red: #FECACA;

                        --tt-color-highlight-purple: #E9D5FF;

                        --tt-color-highlight-orange: #FED7AA;

                    }

                `}

            </style>





            <div className={styles.breadcrumb}>

                <Link to="/">

                    Início

                </Link>





                {primaryDepartment && (

                    <>

                        <ChevronRight

                            size={14}

                        />



                        <Link

                            to={`/departments/${primaryDepartment.id}/procedures`}

                        >

                            {

                                primaryDepartment.name

                            }

                        </Link>

                    </>

                )}





                <ChevronRight

                    size={14}

                />





                <span>

                    {procedure.title}

                </span>

            </div>





            <header className={styles.header}>

                <div

                    className={

                        styles.headerContent

                    }

                >

                    <div className={styles.titleRow}>

                        <h1>

                            {procedure.title}

                        </h1>



                        <span

                            className={`${styles.statusBadge} ${getStatusClass(

                                procedure.status

                            )}`}

                        >

                            {procedure.status}

                        </span>

                    </div>



                    {procedure.description && (

                        <p className={styles.description}>

                            {procedure.description}

                        </p>

                    )}





                    <div

                        className={

                            styles.metadata

                        }

                    >

                        <span>

                            {

                                procedure.writerName

                            }

                        </span>



                        <span>

                            ·

                        </span>



                        <span>

                            Criado em{" "}

                            {

                                procedure.createdAt

                            }

                        </span>



                        <span>

                            ·

                        </span>



                        <span>

                            Atualizado em{" "}

                            {

                                procedure.lastUpdate

                            }

                        </span>

                    </div>





                    {procedure.departments.length >

                        0 && (

                            <div

                                className={

                                    styles.departments

                                }

                            >

                                {procedure.departments.map(

                                    (

                                        department

                                    ) => (

                                        <Link

                                            key={

                                                department.id

                                            }

                                            to={`/departments/${department.id}/procedures`}

                                            className={

                                                styles.departmentTag

                                            }

                                        >

                                            {

                                                department.name

                                            }

                                        </Link>

                                    )

                                )}

                            </div>

                        )}

                </div>





                <div className={styles.actions}>
                    <button
                        type="button"
                        className={`${styles.editButton} ${styles.exportButton}`}
                        onClick={handleExportPdf}
                        disabled={exporting}
                        aria-busy={exporting}
                    >
                        {exporting
                            ? <LoaderCircle size={14} className={styles.exportSpinner} aria-hidden />
                            : <Download size={14} aria-hidden />}
                        {exporting ? "Exportando PDF…" : "Exportar PDF"}
                    </button>

                    {canEdit && (
                        <>
                            <Link
                                to={`/procedures/${procedure.id}/edit`}
                                className={
                                    styles.editButton
                                }
                            >
                                <Pencil
                                    size={14}
                                />
                                Editar
                            </Link>
                            <button
                                type="button"
                                className={
                                    styles.deleteButton
                                }
                                onClick={
                                    handleDelete
                                }
                                disabled={
                                    deleting
                                }
                            >
                                <Trash2
                                    size={14}
                                />
                                {deleting
                                    ? "Excluindo..."
                                    : "Excluir"}
                            </button>
                        </>
                    )}
                </div>

            </header>





            <div

                className={

                    styles.divider

                }

            />





            <ProcedureContent content={procedure.content} />

        </article>

    );

}