import {finalizePresentation} from 'file:///C:/Users/adith/.codex/plugins/cache/openai-primary-runtime/presentations/26.1210.11222/skills/presentations/container_tools/artifact_tool_utils.mjs';
import path from 'node:path';
const d='C:/Users/adith/.codex/plugins/cache/openai-primary-runtime/presentations/26.1210.11222/skills/presentations/container_tools/';
const result=await finalizePresentation({workspaceDir:process.cwd(),candidatePath:path.resolve('work/animated.pptx'),finalPath:path.resolve('outputs/ARVR Virtual Explorer.pptx'),pythonExecutable:process.argv[2],integrityValidatorPath:d+'inspect_presentation_package_integrity.py',layoutValidatorPath:d+'inspect_presentation_layout_geometry.py',layoutArgs:['--expected-slide-size-emu','12192000,6858000','--validate-bullet-geometry'],requestedContentSlideCount:10,explicitTotalSlideCount:11,fontPolicy:{basis:'design',families:['Arial']},receiptPath:path.resolve('work/verified.json'),verifyArtifactToolImport:true});
console.log('Validated')

