import { ProcedureApproval } from "./ProcedureApproval";
import { ProcedureContent } from "@/pages/Procedure/ProcedureContent";
import { ContentVisibilityEditor, InitialVisibility } from "@/components/ContentVisibility/ContentVisibility";
import { useToast } from "@/contexts/ToastContext";
import { getOperationError } from "@/api/operationError";
import {
    useCallback,
    useEffect,
    useRef,
    useState,
} from "react";

import {
    ArrowLeft,
    BookOpen,
    Check,
    ChevronDown,
    LoaderCircle,
    X,
} from "lucide-react";

import {
    Link,
    Navigate,
    useBlocker,
    useNavigate,
    useParams,
    useSearchParams,
} from "react-router";

import { Dialog } from "@base-ui/react/dialog";

import { hasPendingImageUpload, parseTiptapJson, removeImageUploadNodes } from "@/lib/procedure-content";
import { SimpleEditor } from "@/components/tiptap-templates/simple/simple-editor";

import {
    createProcedure,
    getProcedureForEdit,
    updateProcedure,
} from "@/services/procedureService";

import { getDepartments } from "@/services/departmentService";

import { useAuth } from "@/hooks/useAuth";

import type { Department } from "@/types/Department";

import type {
    ProcedureInput,
    ProcedureStatus,
    ProcedureStatusLabel,
} from "@/types/Procedure";

import styles from "./ProcedureForm.module.css";


const EMPTY_FORM: ProcedureInput = {
    title: "",
    description: "",
    content: "",
    departmentIds: [],
    status: 0,
};


function statusLabelToValue(
    status: ProcedureStatusLabel
): ProcedureStatus {
    switch (status) {
        case "Publicado":
            return 1;

        case "Rascunho":
            return 0;
    }
}


export function ProcedureForm() {
    const { procedureId } = useParams();
    const [search] = useSearchParams();
    const department = procedureId ? null : search.get("department");
    return <ProcedureFormPage key={procedureId ?? `new-${department ?? ""}`} procedureId={procedureId} department={department} />;
}

function ProcedureFormPage({ procedureId, department }: { procedureId?: string; department: string | null }) {
    const navigate = useNavigate();
    const notify = useToast();

    const { hasRole, can, user } = useAuth();

    const [nivelMinimo, setNivelMinimo] = useState(0);
    const [initialDepartments, setInitialDepartments] = useState<Department[]>([]);
    const [approvalOnly, setApprovalOnly] = useState(false);
    const [version, setVersion] = useState<number>();
    const [refresh, setRefresh] = useState(0);
    const reload = () => setRefresh(value => value + 1);
    const isAdmin = hasRole("Admin");
    const canReview = !!procedureId && can("procedimentos.consultar-edicao") && can("procedimentos.aprovar") &&
        user?.nivel === "gestor";
    const [savedForm, setSavedForm] = useState<ProcedureInput | null>(null);
    const [initialEditorContent, setInitialEditorContent] = useState<string | null>(null);
    const navigatingAfterSave = useRef(false);
    const continueEditingRef = useRef<HTMLButtonElement>(null);

    const documentationCalloutRef =
        useRef<HTMLDivElement | null>(null);

    const isEditing =
        Boolean(procedureId);

    const canManageProcedure =
        (hasRole("Admin") || hasRole("Editor")) &&
        (procedureId
            ? can("procedimentos.consultar-edicao") && can("procedimentos.atualizar")
            : can("procedimentos.criar"));


    const [
        departments,
        setDepartments,
    ] = useState<Department[]>([]);

    const [
        form,
        setForm,
    ] = useState<ProcedureInput>(
        EMPTY_FORM
    );

    const [
        departmentSelectorOpen,
        setDepartmentSelectorOpen,
    ] = useState(false);

    const [
        loadedFor,
        setLoadedFor,
    ] = useState<string | null>(
        null
    );

    const [
        saving,
        setSaving,
    ] = useState(false);

    const [
        error,
        setError,
    ] = useState("");

    const [
        showFloatingDocumentation,
        setShowFloatingDocumentation,
    ] = useState(false);


    const loadKey =
        `${procedureId ?? "new"}-${refresh}`;

    const loading =
        loadedFor !== loadKey;


    const isDirty = !loading && savedForm !== null && (
        form.title !== savedForm.title ||
        form.description !== savedForm.description ||
        form.status !== savedForm.status ||
        form.departmentIds.length !== savedForm.departmentIds.length ||
        form.departmentIds.some((id) => !savedForm.departmentIds.includes(id)) ||
        (form.content !== savedForm.content && form.content !== initialEditorContent) ||
        (!procedureId && nivelMinimo !== 0)
    );

    const shouldBlock = useCallback(
        () => isDirty && !navigatingAfterSave.current,
        [isDirty]
    );
    const blocker = useBlocker(shouldBlock);

    useEffect(() => {
        if (!isDirty) return;

        function confirmUnload(event: BeforeUnloadEvent) {
            if (!navigatingAfterSave.current) {
                event.preventDefault();
                event.returnValue = true;
            }
        }

        window.addEventListener("beforeunload", confirmUnload);
        return () => window.removeEventListener("beforeunload", confirmUnload);
    }, [isDirty]);

    useEffect(() => {
        let ignore = false;

        async function loadData() {
            try {
                const departmentsData =
                    canManageProcedure ? await getDepartments() : [];

                if (ignore) {
                    return;
                }

                setDepartments(
                    departmentsData
                );

                let initialForm = department && departmentsData.some(item => item.id === department)
                    ? { ...EMPTY_FORM, departmentIds: [department] }
                    : EMPTY_FORM;
                if (procedureId) {
                    const procedure =
                        await getProcedureForEdit(
                            procedureId
                        );

                    if (ignore) {
                        return;
                    }

                    setVersion(procedure.version);
                    setApprovalOnly(procedure.approvalOnly === true);
                    setInitialDepartments(procedure.departments);
                    const content = parseTiptapJson(procedure.content);
                    initialForm = {
                        title:
                            procedure.title,

                        description:
                            procedure.description,

                        content: hasPendingImageUpload(content) && content
                            ? JSON.stringify(removeImageUploadNodes(content))
                            : procedure.content,

                        departmentIds:
                            procedure.departments.map(
                                (department) =>
                                    department.id
                            ),

                        status: isAdmin ? statusLabelToValue(procedure.status) : 0,
                    };
                }

                setForm(initialForm);
                setSavedForm(initialForm);
                setError("");
            } catch (error) {
                console.error(
                    "Erro ao carregar formulário:",
                    error
                );

                if (ignore) {
                    return;
                }

                setError(
                    "Não foi possível carregar os dados do formulário."
                );
            } finally {
                if (!ignore) {
                    setLoadedFor(
                        loadKey
                    );
                }
            }
        }

        loadData();

        return () => {
            ignore = true;
        };
    }, [
        procedureId,
        department,
        loadKey,
        canManageProcedure,
        isAdmin,
    ]);


    useEffect(() => {
        const element =
            documentationCalloutRef.current;

        if (!element) {
            return;
        }

        const observer =
            new IntersectionObserver(
                ([entry]) => {
                    setShowFloatingDocumentation(
                        !entry.isIntersecting
                    );
                },
                {
                    threshold: 0,
                }
            );

        observer.observe(
            element
        );

        return () => {
            observer.disconnect();
        };
    }, [loading]);


    function handleChange(
        field:
            | "title"
            | "description"
            | "content",
        value: string
    ) {
        setForm((current) => ({
            ...current,
            [field]: value,
        }));
    }


    function handleStatusChange(
        value: string
    ) {
        const status =
            Number(
                value
            ) as ProcedureStatus;

        setForm((current) => ({
            ...current,
            status,
        }));
    }


    function handleDepartmentToggle(
        departmentId: string
    ) {
        setForm((current) => {
            const alreadySelected =
                current.departmentIds.includes(
                    departmentId
                );

            return {
                ...current,

                departmentIds:
                    alreadySelected
                        ? current.departmentIds.filter(
                            (id) =>
                                id !== departmentId
                        )
                        : [
                            ...current.departmentIds,
                            departmentId,
                        ],
            };
        });

        setError("");
    }


    function handleRemoveDepartment(
        departmentId: string
    ) {
        setForm((current) => ({
            ...current,

            departmentIds:
                current.departmentIds.filter(
                    (id) =>
                        id !== departmentId
                ),
        }));
    }


    async function handleSubmit(
        event:
            React.FormEvent<HTMLFormElement>
    ) {
        event.preventDefault();
        if (saving || !savedForm) return;

        if (hasPendingImageUpload(parseTiptapJson(form.content))) {
            setError("Conclua o envio das imagens ou remova os blocos de upload antes de salvar.");
            return;
        }

        if (
            form.departmentIds.length ===
            0
        ) {
            setError(
                "Selecione pelo menos um departamento."
            );

            return;
        }

        let action = "atualizar o procedimento";
        let success = "Procedimento atualizado com sucesso.";

        if (form.status === 0) {
            action = "salvar o rascunho";
            success = "Rascunho salvo com sucesso.";
        } else if (!procedureId) {
            action = "criar o procedimento";
            success = "Procedimento criado e publicado com sucesso.";
        } else if (savedForm.status === 0) {
            action = "publicar o procedimento";
            success = "Procedimento publicado com sucesso.";
        }

        setSaving(true);
        setError("");

        try {
            let procedure;

            if (procedureId) {
                procedure =
                    await updateProcedure(
                        procedureId,
                        form, version
                    );
            } else {
                procedure =
                    await createProcedure(
                        form, nivelMinimo
                    );
            }

            notify({ type: "success", message: success });
            setSavedForm(form);
            setInitialEditorContent(form.content);
            navigatingAfterSave.current = true;
            try {
                if (form.status === 0 && procedureId)
                    reload();
                else
                    navigate(form.status === 0 ? `/procedures/${procedure.id}/edit` : `/procedures/${procedure.id}`);
            } finally {
                navigatingAfterSave.current = false;
            }
        } catch (error) {
            const message = getOperationError(error, `Não foi possível ${action}.`);
            if (message) {
                setError(message);
                notify({ type: "error", message });
            }
        } finally {
            setSaving(false);
        }
    }


    if (!canManageProcedure && !canReview) {
        return (
            <Navigate
                to={
                    procedureId
                        ? `/procedures/${procedureId}`
                        : "/"
                }
                replace
            />
        );
    }


    if (loading) {
        return (
            <div
                className={
                    styles.loading
                }
            >
                <LoaderCircle
                    size={24}
                    className={
                        styles.loadingIcon
                    }
                />
            </div>
        );
    }


    if (!savedForm && error) {
        return <div className={styles.page}>
            <p role="alert">{error}</p>
            <button type="button" className={styles.cancelButton} onClick={reload}>Tentar novamente</button>
        </div>;
    }

    const approval = procedureId && version !== undefined && (
        <ProcedureApproval key={loadKey} id={procedureId} version={version}
            disabled={isDirty || saving} onVersion={setVersion} reload={reload} />
    );

    if (!canManageProcedure || approvalOnly) {
        return <div className={styles.page}>
            <Link to="/procedures/drafts">Voltar aos rascunhos</Link>
            <h1>{form.title}</h1>
            <p>{form.description}</p>
            {approval}
            <ProcedureContent content={form.content} />
        </div>;
    }

    const editableDepartmentIds = new Set(departments.map(item => item.id));
    const selectedDepartments = [...departments, ...initialDepartments.filter(item => !editableDepartmentIds.has(item.id))]
        .filter(item => form.departmentIds.includes(item.id));


    return (
        <div className={styles.page}>
            <Dialog.Root
                open={blocker.state === "blocked"}
                onOpenChange={(open) => {
                    if (!open && blocker.state === "blocked") blocker.reset();
                }}
            >
                <Dialog.Portal>
                    <Dialog.Backdrop className={styles.discardBackdrop} />
                    <Dialog.Popup className={styles.discardDialog} initialFocus={continueEditingRef}>
                        <Dialog.Title>Descartar alterações?</Dialog.Title>
                        <Dialog.Description>
                            Você possui alterações não salvas neste procedimento. Se sair agora, todas as alterações realizadas desde o último salvamento serão perdidas.
                        </Dialog.Description>
                        <div className={styles.discardActions}>
                            <Dialog.Close ref={continueEditingRef} className={styles.cancelButton}>
                                Continuar editando
                            </Dialog.Close>
                            <button
                                type="button"
                                className={styles.saveButton}
                                disabled={saving}
                                onClick={() => blocker.proceed?.()}
                            >
                                Descartar alterações
                            </button>
                        </div>
                    </Dialog.Popup>
                </Dialog.Portal>
            </Dialog.Root>
            <Link
                to={
                    procedureId
                        ? `/procedures/${procedureId}`
                        : "/"
                }
                className={
                    styles.back
                }
            >
                <ArrowLeft
                    size={15}
                />

                Voltar
            </Link>


            <header
                className={
                    styles.header
                }
            >
                <h1>
                    {isEditing
                        ? "Editar procedimento"
                        : "Novo procedimento"}
                </h1>

                <p>
                    {isEditing
                        ? "Atualize as informações e o conteúdo do procedimento."
                        : "Crie um novo procedimento para a base de conhecimento."}
                </p>
            </header>


            <div
                ref={
                    documentationCalloutRef
                }
                className={
                    styles.documentationCallout
                }
            >
                <div
                    className={
                        styles.documentationCalloutContent
                    }
                >
                    <div
                        className={
                            styles.documentationIcon
                        }
                    >
                        <BookOpen
                            size={20}
                        />
                    </div>

                    <div
                        className={
                            styles.documentationText
                        }
                    >
                        <strong>
                            Padrão de documentação
                        </strong>

                        <span>
                            Consulte o modelo recomendado para estruturar
                            títulos, resumos e conteúdos da Wiki.
                        </span>
                    </div>
                </div>

                <Link
                    to="/documentation-standard"
                    target="_blank"
                    rel="noopener noreferrer"
                    className={
                        styles.documentationLink
                    }
                >
                    Consultar padrão
                </Link>
            </div>


            {approval}

            <form
                inert={saving}
                className={
                    styles.form
                }
                onSubmit={
                    handleSubmit
                }
            >
                <div
                    className={
                        styles.field
                    }
                >
                    <label
                        htmlFor="title"
                    >
                        Título
                    </label>

                    <input
                        id="title"
                        type="text"
                        value={
                            form.title
                        }
                        onChange={(
                            event
                        ) =>
                            handleChange(
                                "title",
                                event.target
                                    .value
                            )
                        }
                        placeholder="Ex: Configuração de ONU"
                        required
                    />
                </div>


                <div
                    className={
                        styles.field
                    }
                >
                    <label
                        htmlFor="description"
                    >
                        Descrição
                    </label>

                    <textarea
                        id="description"
                        value={
                            form.description
                        }
                        onChange={(
                            event
                        ) =>
                            handleChange(
                                "description",
                                event.target
                                    .value
                            )
                        }
                        placeholder="Breve descrição do procedimento"
                        rows={3}
                        required
                    />
                </div>


                <div
                    className={
                        styles.field
                    }
                >
                    <label>
                        Departamentos
                    </label>

                    <div
                        className={
                            styles.departmentSelector
                        }
                    >
                        {selectedDepartments.length >
                            0 && (
                                <div
                                    className={
                                        styles.selectedDepartments
                                    }
                                >
                                    {selectedDepartments.map(
                                        (
                                            department
                                        ) => (
                                            <div
                                                key={
                                                    department.id
                                                }
                                                className={
                                                    styles.departmentChip
                                                }
                                            >
                                                <span>
                                                    {
                                                        department.name
                                                    }
                                                </span>

                                                <button
                                                    type="button"
                                                    className={
                                                        styles.removeDepartment
                                                    }
                                                    onClick={() =>
                                                        handleRemoveDepartment(
                                                            department.id
                                                        )
                                                    }
                                                    disabled={!editableDepartmentIds.has(department.id)}
                                                    aria-label={`Remover ${department.name}`}
                                                >
                                                    <X
                                                        size={
                                                            12
                                                        }
                                                    />
                                                </button>
                                            </div>
                                        )
                                    )}
                                </div>
                            )}


                        <button
                            type="button"
                            className={`${styles.selectControl} ${
                                departmentSelectorOpen
                                    ? styles.selectControlOpen
                                    : ""
                            }`}
                            onClick={() =>
                                setDepartmentSelectorOpen(
                                    (
                                        current
                                    ) =>
                                        !current
                                )
                            }
                            aria-expanded={
                                departmentSelectorOpen
                            }
                        >
                            <span>
                                {form
                                    .departmentIds
                                    .length ===
                                    0
                                    ? "Selecione um ou mais departamentos"
                                    : `${form.departmentIds.length} departamento${
                                        form
                                            .departmentIds
                                            .length !==
                                        1
                                            ? "s"
                                            : ""
                                    } selecionado${
                                        form
                                            .departmentIds
                                            .length !==
                                        1
                                            ? "s"
                                            : ""
                                    }`}
                            </span>

                            <ChevronDown
                                size={16}
                                className={`${styles.selectChevron} ${
                                    departmentSelectorOpen
                                        ? styles.selectChevronOpen
                                        : ""
                                }`}
                            />
                        </button>


                        {departmentSelectorOpen && (
                            <div
                                className={
                                    styles.departmentOptions
                                }
                            >
                                {departments.length >
                                0 ? (
                                    departments.map(
                                        (
                                            department
                                        ) => {
                                            const selected =
                                                form.departmentIds.includes(
                                                    department.id
                                                );

                                            return (
                                                <button
                                                    key={
                                                        department.id
                                                    }
                                                    type="button"
                                                    className={`${styles.departmentOption} ${
                                                        selected
                                                            ? styles.departmentOptionSelected
                                                            : ""
                                                    }`}
                                                    onClick={() =>
                                                        handleDepartmentToggle(
                                                            department.id
                                                        )
                                                    }
                                                >
                                                    <span
                                                        className={`${styles.checkbox} ${
                                                            selected
                                                                ? styles.checkboxSelected
                                                                : ""
                                                        }`}
                                                    >
                                                        {selected && (
                                                            <Check
                                                                size={
                                                                    13
                                                                }
                                                            />
                                                        )}
                                                    </span>

                                                    <span>
                                                        {
                                                            department.name
                                                        }
                                                    </span>
                                                </button>
                                            );
                                        }
                                    )
                                ) : (
                                    <div
                                        className={
                                            styles.noDepartments
                                        }
                                    >
                                        Nenhum departamento disponível.
                                    </div>
                                )}
                            </div>
                        )}
                    </div>
                </div>


                <div
                    className={
                        styles.field
                    }
                >
                    {procedureId
                        ? <ContentVisibilityEditor kind="procedimentos" id={procedureId} />
                        : <InitialVisibility value={nivelMinimo} onChange={setNivelMinimo} disabled={saving} />}
                    {isAdmin && <>
                    <label
                        htmlFor="status"
                    >
                        Status
                    </label>

                    <select
                        id="status"
                        value={
                            form.status
                        }
                        onChange={(
                            event
                        ) =>
                            handleStatusChange(
                                event.target
                                    .value
                            )
                        }
                    >
                        <option
                            value={0}
                        >
                            Rascunho
                        </option>

                        <option
                            value={1}
                        >
                            Publicado
                        </option>
                    </select>
                    </>}
                </div>


                <div
                    className={
                        styles.field
                    }
                >
                    <label>
                        Conteúdo
                    </label>

                    <div
                        className={
                            styles.editorWrapper
                        }
                    >
                        <SimpleEditor
                            onReady={(content) => setInitialEditorContent((initial) => initial ?? content)}
                            value={
                                form.content
                            }
                            onChange={(
                                content
                            ) =>
                                handleChange(
                                    "content",
                                    content
                                )
                            }
                        />
                    </div>
                </div>


                {error && (
                    <div
                        className={
                            styles.error
                        }
                        role="alert"
                    >
                        {error}
                    </div>
                )}


                <div
                    className={
                        styles.actions
                    }
                >
                    <Link
                        to={
                            procedureId
                                ? `/procedures/${procedureId}`
                                : "/"
                        }
                        className={
                            styles.cancelButton
                        }
                    >
                        Cancelar
                    </Link>

                    <button
                        type="submit"
                        className={
                            styles.saveButton
                        }
                        disabled={
                            saving || !savedForm
                        }
                    >
                        {saving
                            ? "Salvando..."
                            : form.status ===
                                0
                                ? "Salvar rascunho"
                                : isEditing
                                    ? "Publicar alterações"
                                    : "Publicar procedimento"}
                    </button>
                </div>
            </form>


            {showFloatingDocumentation && (
                <Link
                    to="/documentation-standard"
                    target="_blank"
                    rel="noopener noreferrer"
                    className={
                        styles.floatingDocumentation
                    }
                    title="Consultar padrão de documentação"
                >
                    <BookOpen
                        size={18}
                    />

                    <span>
                        Consultar padrão
                    </span>
                </Link>
            )}
        </div>
    );
}