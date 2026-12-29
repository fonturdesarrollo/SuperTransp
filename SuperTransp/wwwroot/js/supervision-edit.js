(function () {
	// Acceso a datos y rutas desde la vista
	const data = window.supervisionEditData || {};

	function confirmDeletion(url) {
		const userConfirmed = confirm("¿Está seguro de que desea eliminar este registro?");
		if (userConfirmed) {
			window.location.href = url;
		}
	}

	// Pictures required per vehicle: 3 for moto taxi (mode 4), 5 for the other modes (taxi included)
	const requiredPictures = document.querySelector('[name="ModeId"]').value === "4" ? 3 : 5;

	Dropzone.autoDiscover = false;
	const dropzone = new Dropzone("#myDropzone", {
		url: data.saveFilesUrl,
		autoProcessQueue: true,
		paramName: "file",
		maxFilesize: 10,
		acceptedFiles: ".jpg,.jpeg,.png,.gif,.webp",
		dictDefaultMessage: "Arrastra las imágenes aquí o haga clic para agregarlas.",
		addRemoveLinks: false,
		maxFiles: requiredPictures,
		headers: {
			"RequestVerificationToken": $('input[name="__RequestVerificationToken"]').val()
		},
		params: {
			stateName: document.querySelector('[name="StateName"]').value,
			driverIdentityDocument: document.querySelector('[name="DriverIdentityDocument"]').value,
			partnerNumber: data.partnerNumber,
			publicTransportGroupRif: data.publicTransportGroupRif,
			driverId: data.driverId,
			driverPublicTransportGroupId: data.driverPublicTransportGroupId,
		},
		init: function () {
			this.on("addedfile", function (file) {
				if (this.files.length > requiredPictures) {
					this.removeFile(file);
					alert("Solo se pueden subir hasta " + requiredPictures + " imágenes.");
					return;
				}
				console.log("Archivo agregado:", file);
			});
			this.on("removedfile", function (file) {
				console.log("Archivo eliminado:", file);
			});
			this.on("queuecomplete", function () {
				let uploadedFiles = this.getAcceptedFiles().filter(f => f.status === Dropzone.SUCCESS);
				if (uploadedFiles.length > 0 && uploadedFiles.length <= requiredPictures) {
					alert("Todas las imágenes han sido cargadas correctamente.");
				}
			});
			this.on("error", function (file, errorMessage) {
				alert("Hubo un error al subir la imagen: " + errorMessage);
			});
		}
	});

	dropzone.hiddenFileInput.removeAttribute("multiple");

	$("#btnDeleteImages").on("click", function () {
		if (confirm("¿Está seguro de que desea eliminar todas las imágenes?")) {
			$.ajax({
				url: data.deleteAllPicturesUrl,
				type: "POST",
				headers: {
					'RequestVerificationToken': $('input[name="__RequestVerificationToken"]').val()
				},
				data: {
					stateName: document.querySelector('[name="StateName"]').value,
					publicTransportGroupRif: data.publicTransportGroupRif,
					partnerNumber: data.partnerNumber,
					publicTransportGroupId: data.publicTransportGroupId,
					driverId: data.driverId,
					driverPublicTransportGroupId: data.driverPublicTransportGroupId,
				},
				success: function () {
					alert("Las imágenes fueron eliminadas correctamente.");
					if (Dropzone.instances.length > 0) {
						Dropzone.instances[0].removeAllFiles(true);
					}
				},
				error: function () {
					alert("Ocurrió un error al intentar eliminar las imágenes.");
				}
			});
		}
	});

	const fileUrls = data.fileUrls || [];
	const container = document.getElementById('thumbnail-container');

	function isImage(url) {
		return /\.(jpg|jpeg|png|gif|bmp|webp)$/i.test(url);
	}

	function getFileName(url) {
		return url.split('/').pop();
	}

	// Deletes a saved picture at once (file and record), without waiting for the form to be saved
	function addDeleteButton(element, picture) {
		const button = document.createElement('span');
		button.textContent = '\u00D7';
		button.title = 'Eliminar esta imagen';
		button.setAttribute('role', 'button');
		button.setAttribute('aria-label', 'Eliminar esta imagen');
		button.tabIndex = 0;
		button.style.cssText = 'position:absolute;top:-8px;right:-8px;width:24px;height:24px;line-height:22px;border-radius:50%;' +
			'background:#dc3545;color:#fff;font-size:18px;font-weight:bold;text-align:center;cursor:pointer;box-shadow:0 1px 4px rgba(0,0,0,.4);';

		let deleting = false;

		function deletePicture(event) {
			event.preventDefault();
			event.stopPropagation(); // The thumbnail opens the picture

			if (deleting || !confirm("¿Está seguro de que desea eliminar esta imagen? Se eliminará de inmediato y no se podrá recuperar. " +
				"Para actualizar la supervisión el vehículo debe tener " + requiredPictures + " imágenes.")) {
				return;
			}

			deleting = true;

			$.ajax({
				url: data.deletePictureUrl,
				type: "POST",
				headers: {
					'RequestVerificationToken': $('input[name="__RequestVerificationToken"]').val()
				},
				data: { supervisionPictureId: picture.supervisionPictureId },
				success: function (response) {
					if (!response.success) {
						deleting = false;
						alert(response.message);
						return;
					}

					// isOkToSave counts these to know how many pictures are missing
					data.pictures = data.pictures.filter(p => p !== picture);
					element.remove();
				},
				error: function () {
					deleting = false;
					alert("Ocurrió un error al intentar eliminar la imagen.");
				}
			});
		}

		button.addEventListener('click', deletePicture);
		button.addEventListener('keydown', event => {
			if (event.key === 'Enter' || event.key === ' ') deletePicture(event);
		});

		element.appendChild(button);
	}

	if (container && Array.isArray(fileUrls)) {
		fileUrls.forEach((url, index) => {
			// Same order as fileUrls: both come from Model.Pictures
			const picture = (data.pictures || [])[index];
			const element = document.createElement('div');
			element.style.position = 'relative';
			element.style.display = 'inline-block';
			element.style.margin = '5px';
			element.style.cursor = 'pointer';

			if (isImage(url)) {
				const img = document.createElement('img');
				img.src = url;
				img.alt = 'Thumbnail';
				img.style.width = '100px';
				img.style.height = 'auto';
				element.appendChild(img);
			} else if (/\.pdf$/i.test(url)) {
				const pdfIcon = document.createElement('img');
				pdfIcon.src = data.pdfIconUrl;
				pdfIcon.alt = 'PDF';
				pdfIcon.style.width = '100px';
				pdfIcon.style.height = 'auto';
				pdfIcon.title = getFileName(url);
				element.appendChild(pdfIcon);
			}

			element.addEventListener('click', () => {
				window.open(url, '_blank');
			});

			if (data.canDeletePictures && picture) {
				addDeleteButton(element, picture);
			}

			container.appendChild(element);
		});
	}

	document.addEventListener("DOMContentLoaded", function () {
		function handleInput(selector, transformFunction) {
			var inputElement = document.querySelector(selector);
			if (inputElement) {
				inputElement.addEventListener("input", function () {
					inputElement.value = transformFunction(inputElement.value);
				});
				inputElement.addEventListener("keydown", function (event) {
					if (event.key === "Tab" || event.key === " " || event.code === "Space") {
						event.preventDefault();
					}
				});
			}
		}
		handleInput("[name='Plate']", function (value) {
			return value.toUpperCase().replace(/\s+/g, "");
		});
	});

	document.addEventListener("DOMContentLoaded", function () {
		function handleInputRemarks(selector, transformFunction) {
			const inputElement = document.querySelector(selector);
			if (inputElement) {
				inputElement.addEventListener("input", function () {
					const start = inputElement.selectionStart;
					const end = inputElement.selectionEnd;

					const transformed = transformFunction(inputElement.value);

					if (inputElement.value !== transformed) {
						inputElement.value = transformed;
						inputElement.setSelectionRange(start, end);
					}
				});
			}
		}

		handleInputRemarks("[name='Remarks']", sanitizeInputValue);
	});

	function handleSaveRequest(event) {
		if (event) {
			event.preventDefault();
		}
		if (!isOkToSave()) {
			return false;
		}
		if (!confirm("¿Está seguro que desea actualizar los registros?")) {
			return false;
		}
		$("#saveRequest").closest("form").trigger("submit");
	}

	$("body").on("click", "#saveRequest", function (event) {
		handleSaveRequest(event);
	});

	$("body").on("click", "#saveRequestX", function (event) {
		event.preventDefault();
		if (confirm("¿Está seguro de que desea actualizar los registros?")) {
			$(this).closest("form")[0].submit();
		}
	});

	$("body").on("click", "#saveRequestXX", function (event) {
		event.preventDefault();
		if (confirm("¿Está seguro de que desea actualizar los registros?")) {
			$(this).closest("form")[0].submit();
		}
	});

	$("form").on("submit", function (e) {
		e.preventDefault();
		if ($(this).valid()) {
			var paramValue1 = $('#DriverId').val();
			var paramValue2 = $('#Plate').val();
			$.ajax({
				url: data.checkExistingPlateUrl,
				data: {
					paramValue1: paramValue1,
					paramValue2: paramValue2
				},
				success: function (plateResult) {
					if (plateResult != "OK") {
						showMsg(plateResult);
						return;
					}

					// Plate is free: now check the NIV / serials against other vehicles
					$.ajax({
						url: data.checkVehicleIdentifiersUrl,
						data: {
							paramValue1: paramValue1,
							paramValue2: $('#ModeId').val(),
							niv: $('#Niv').val(),
							bodySerial: $('#BodySerialNumber').val(),
							engineSerial: $('#EngineSerialNumber').val(),
							withVehicle: $("#DriverWithVehicle option:selected").text() === "Sí"
						},
						success: function (identifiersResult) {
							showMsg(identifiersResult);
						},
						cache: false
					});
				},
				cache: false
			});
		}
	});

	$(window).on("beforeunload", function () {
		$("#loadingOverlay").show();
	});

	// Soft NIV (VIN) format check: letters and numbers only, no I, O or Q, at least 4 characters.
	// Returns a message when the value is clearly wrong, otherwise "". The usual length (17) is only a warning, see isUnusualNivLength.
	function nivFormatError(niv) {
	    const value = (niv || "").trim();

	    if (value === "" || /^N\s*\/\s*[DA]$/i.test(value)) {
	        return "";
	    }

	    if (!/^[A-Za-z0-9]+$/.test(value)) {
	        return "El NIV solo puede contener letras y números, sin espacios ni guiones.";
	    }

	    if (/[IOQ]/i.test(value)) {
	        return "El NIV no puede contener las letras I, O ni Q (se confunden con 1 y 0).";
	    }

	    if (value.length > 17) {
	        return "El NIV no puede tener más de 17 caracteres.";
	    }

	    if (value.length < 4) {
	        return "El NIV es demasiado corto, normalmente tiene 17 caracteres (mínimo 4).";
	    }

	    return "";
	}

	// Body and engine serials: letters and numbers only, at most 20 characters (empty and N/D are allowed)
function serialFormatError(serial, label) {
	    const value = (serial || "").trim();

	    if (value === "" || /^N\s*\/\s*[DA]$/i.test(value)) {
	        return "";
	    }

	    if (!/^[A-Za-z0-9]+$/.test(value)) {
	        return "El serial de " + label + " solo puede contener letras y números, sin espacios ni caracteres especiales.";
	    }

	    if (value.length > 20) {
	        return "El serial de " + label + " no puede tener más de 20 caracteres.";
	    }

	    return "";
}

function isUnusualNivLength(niv) {
	    const value = (niv || "").trim();
	    return value !== "" && !/^N\s*\/\s*[DA]$/i.test(value) && value.length !== 17;
	}

	function isOkToSave() {
		let firstInvalidField = null;
		let message = "";
		const dz = Dropzone.forElement("#myDropzone");
		const uploaded = dz.getAcceptedFiles().filter(f => f.status === Dropzone.SUCCESS);
		const val = id => $(`#${id}`).val();
		// N/D and N/A (any case) are placeholders, not real values: for these three boxes they count as empty
		const isSerialPlaceholder = id => ["Niv", "BodySerialNumber", "EngineSerialNumber"].includes(id) && /^\s*N\s*\/\s*[DA]\s*$/i.test(val(id) || "");
		const isEmpty = id => { const v = val(id); return v === "" || (typeof v === "string" && v.trim() === "") || isSerialPlaceholder(id); };

		const validateField = (condition, fieldId, msg) => {
			if (condition && !firstInvalidField) {
				firstInvalidField = `#${fieldId}`;
				message = msg;
			}
		};

		validateField(isEmpty("DriverWithVehicle") && val("DriverWithVehicle") !== "False", "DriverWithVehicle", "Debe indicar si el asociado posee o no vehículo");

		if ($("#DriverWithVehicle option:selected").text() === "Sí") {
			const requiredFields = [
				["InPerson", "Debe indicar si el asociado se presentó o no a la supervisión"],
				["WorkingVehicle", "Debe indicar si el vehículo está operativo o no"],
				["FailureTypeId", "Debe indicar el tipo de falla", () => val("WorkingVehicle") === "False"],
				["Plate", "Debe colocar la placa"],
				["Year", "Debe seleccionar el año del vehículo"],
				["Make", "Debe seleccionar la marca del vehículo"],
				["VehicleDataId", "Debe seleccionar el modelo del vehículo"],
				["Passengers", "Debe seleccionar la cantidad de asientos"],
				["RimId", "Debe seleccionar el tipo de neumáticos"],
				["Wheels", "Debe seleccionar la cantidad de neumáticos"],
				["FuelTypeId", "Debe seleccionar el tipo de combustible"],
				["TankCapacity", "Debe seleccionar la capacidad del tanque de combustible"],
				["BatteryId", "Debe seleccionar el tipo de batería"],
				["NumberOfBatteries", "Debe seleccionar la cantidad de baterías"],
				["MotorOilId", "Debe seleccionar el tipo de aceite"],
				["Liters", "Debe seleccionar los litros de aceite"],
				["Niv", "Debe colocar el NIV del vehículo", () => ["1", "2", "5", "6"].includes(val("ModeId"))],
				["FingerprintTrouble", "Debe seleccionar si tiene o no problemas con la huella"],
				["FailureTypeId", "Debe seleccionar si tiene o no alguna falla"]
			];

			requiredFields.forEach(([id, msg, cond]) => {
				validateField(isEmpty(id) && (!cond || cond()), id, msg);
			});

			const nivApplies = ["1", "2", "5", "6"].includes(val("ModeId"));
			validateField(nivApplies && nivFormatError(val("Niv")) !== "", "Niv", nivFormatError(val("Niv")));
			validateField(serialFormatError(val("BodySerialNumber"), "carrocería") !== "", "BodySerialNumber", serialFormatError(val("BodySerialNumber"), "carrocería"));
			validateField(serialFormatError(val("EngineSerialNumber"), "motor") !== "", "EngineSerialNumber", serialFormatError(val("EngineSerialNumber"), "motor"));

			const pictures = data.pictures || [];
			const totalPics = pictures.length;
			const modeId = val("ModeId");

			if (uploaded.length > 0) {
				const modeMessage = validateMode(modeId, uploaded, totalPics);
				if (modeMessage && !firstInvalidField) {
					firstInvalidField = "#myDropzone";
					message = modeMessage;
				}
			} else if (totalPics === 0 && !firstInvalidField) {
				firstInvalidField = "#myDropzone";
				message = "Debe agregar imágenes del vehículo para poder actualizar. Recuerde agregar la foto del carnet o certificado de circulación.";
			} else {
				const modeMessage = validateMode(modeId, uploaded, totalPics);
				if (modeMessage && !firstInvalidField) {
					firstInvalidField = "#myDropzone";
					message = modeMessage;
				}
			}
		}

		if (firstInvalidField && message !== "") {
			const el = $(firstInvalidField);
			if (el.length) {
				el.addClass("is-invalid");
				el.on("input", function () {
					$(this).removeClass("is-invalid");
				});
				el[0].scrollIntoView({ behavior: "smooth", block: "center" });
				el.focus();
			}
			alert(message);
			return false;
		}

		if ($("#DriverWithVehicle option:selected").text() === "Sí" && ["1", "2", "5", "6"].includes(val("ModeId")) && isUnusualNivLength(val("Niv"))
			&& !confirm("El NIV tiene " + val("Niv").trim().length + " caracteres y lo habitual son 17. ¿Desea continuar de todos modos?")) {
			$("#Niv").focus();
			return false;
		}
		return true;
	}

	// Pictures rule: the vehicle must end up with the required number of pictures.
	//  - nothing uploaded: the pictures it already has must reach the required number
	//  - uploading the full set replaces the current pictures
	//  - uploading fewer adds them to the current ones (the current pictures are kept) as long as the total is the required number
	function validateMode(modeId, uploaded, currentTotalPictures) {
		const required = requiredPictures;
		const uploadedCount = uploaded.length;
		const missing = required - currentTotalPictures;

		if (uploadedCount === 0) {
			if (currentTotalPictures >= required) return "";
			return "El vehículo requiere de " + required + " imágenes y actualmente tiene " + currentTotalPictures +
				". Haga clic en el recuadro: Cargar imágenes, y agregue " + missing + " imagen(es) adicional(es) (las actuales se conservan). Recuerde agregar la foto del carnet o certificado de circulación.";
		}

		if (uploadedCount === required) return "";
		if (missing > 0 && uploadedCount === missing) return "";

		let message = "El vehículo requiere de " + required + " imágenes, actualmente tiene " + currentTotalPictures + " y está agregando " + uploadedCount + ". ";
		if (missing > 0) {
			message += "Agregue " + missing + " imagen(es) adicional(es) (las actuales se conservan) o agregue " + required + " imágenes (las actuales serán sustituidas).";
		} else {
			message += "Agregue " + required + " imágenes (las actuales serán sustituidas).";
		}
		return message + " Recuerde agregar la foto del carnet o certificado de circulación.";
	}

	function showMsg(hasCurrentJob) {
		if (hasCurrentJob != "OK") {
			alert(hasCurrentJob);
			return false;
		} else {
			$("form").unbind('submit').submit();
		}
	}

	// Tank capacity 0 only applies to electric vehicles (FuelTypeId 6): for them 0 is the only option shown,
	// for any other fuel type 0 is hidden and the list works as usual.
	// Default value: 0 for electric, 5 for any other fuel type (applied when the fuel type is changed by the user,
	// and on load only if the capacity is empty or 0, so a saved capacity is never overwritten)
	function updateTankCapacityOptions(applyDefault) {
		const isElectric = $("#FuelTypeId").val() === "6";
		const $tank = $("#TankCapacity");

		$tank.find("option").each(function () {
			const optionValue = $(this).val();
			const hide = optionValue !== "" && (isElectric ? optionValue !== "0" : optionValue === "0");
			$(this).prop("hidden", hide).prop("disabled", hide);
		});

		if (isElectric) {
			$tank.val("0");
		} else if (applyDefault === true || $tank.val() === "0" || $tank.val() === "" || $tank.val() === null) {
			$tank.val("5");
		}
	}

	$("#FuelTypeId").on("change", function () { updateTankCapacityOptions(true); });

	function setTransportTypeDefaultValues(modeId) {
		if (data.driverWithVehicle === 'False') {
			switch (modeId) {
				case "3":
					$('#Passengers').val("4");
					$('#Wheels').val("4");
					$('#FuelTypeId').val("1");
					$('#BatteryId').val("1");
					$('#TankCapacity').val("50");
					$('#NumberOfBatteries').val("1");
					$('#Liters').val("4");
					break;
				case "4":
					$('#Passengers').val("2");
					$('#Wheels').val("2");
					$('#FuelTypeId').val("1");
					$('#BatteryId').val("9");
					$('#TankCapacity').val("10");
					$('#NumberOfBatteries').val("1");
					$('#Liters').val("1");
					break;
			}
		}
	}

	$(document).ready(function () {
		setTimeout(function () {
			$("#successMessage").fadeOut("slow");
		}, 2500);

		$('#Plate').on('keydown', function (e) {
			if (e.key === "Enter") {
				e.preventDefault();
				return false;
			}
		});

		// NIV, body serial and engine serial: always uppercase; NIV at most 17 characters, serials letters and numbers only and at most 20
		$('#Niv, #BodySerialNumber, #EngineSerialNumber').on('input', function () {
			const start = this.selectionStart;
			const end = this.selectionEnd;
			const isNiv = this.id === 'Niv';
			const clean = isNiv ? this.value : this.value.replace(/[^A-Za-z0-9]/g, '');
			this.value = clean.toUpperCase().slice(0, isNiv ? 17 : 20);
			if (start !== null) this.setSelectionRange(start, end);
		}).each(function () {
			this.value = this.value.toUpperCase();
			// A loaded N/D or N/A is not a valid value: show the box empty
			if (/^\s*N\s*\/\s*[DA]\s*$/.test(this.value)) this.value = "";
		});

		setTransportTypeDefaultValues($("#ModeId").val());
		updateTankCapacityOptions();

		$('#Plate').on('input', function () {
			const value = $(this).val();
			const sanitizedValue = value.replace(/[^a-zA-Z0-9\s]/g, '');
			$(this).val(sanitizedValue);
		});

		if ($('#DriverWithVehicle').val() == "True") {
			const btn = document.getElementById('saveRequestXX');
			btn.style.display = 'none';
			$('#additionalFieldsX').css({ visibility: 'visible', opacity: '1', height: 'auto', overflow: 'visible' });
			$('#additionalFields').css({ visibility: 'visible', opacity: '1', height: 'auto', overflow: 'visible' });
		} else {
			if ($('#InPerson').val() === "False") {
				$('#InPerson').val("");
			}
			const btn = document.getElementById('saveRequestXX');
			btn.style.display = '';
		}

		if ($('#InPerson').val() == "False") {
			const btn = document.getElementById('saveRequestX');
			if ($('#VehicleDataId').val() == "" || $('#VehicleDataId').val() == null) {
				$('#additionalFields').css({ opacity: '0', visibility: 'hidden', height: '0', overflow: 'hidden' });
				btn.style.display = '';
			} else {
				btn.style.display = 'none';
				$('#additionalFieldsX').css({ visibility: 'visible', opacity: '1', height: 'auto', overflow: 'visible' });
				$('#additionalFields').css({ visibility: 'visible', opacity: '1', height: 'auto', overflow: 'visible' });
			}
		} else {
			const btn = document.getElementById('saveRequestX');
			btn.style.display = 'none';
		}

		$('#DriverWithVehicle').change(function (event) {
			if ($(this).val() === "True") {
				const btn = document.getElementById('saveRequestXX');
				btn.style.display = 'none';
				$('#additionalFieldsX').css({ visibility: 'visible', opacity: '1', height: 'auto', overflow: 'visible' });
			} else if ($(this).val() === "False") {
				$('#additionalFieldsX').css({ opacity: '0', visibility: 'hidden', height: '0', overflow: 'hidden' });
				if (!data.isTotalAccess) {
					alert("No tiene permiso de modificar registros.");
				} else {
					if (confirm("¿Está seguro de que desea actualizar los registros?")) {
						$(this).closest("form")[0].submit();
					} else {
						$('#DriverWithVehicle').val("");
					}
				}
			}
		});


		$('#InPerson').change(function (event) {
			if ($(this).val() === "True") {
				$('#additionalFields').css({ visibility: 'visible', opacity: '1', height: 'auto', overflow: 'visible' });
			} else if ($(this).val() === "False") {
				$('#additionalFields').css({ opacity: '0', visibility: 'hidden', height: '0', overflow: 'hidden' });
				if (!data.isTotalAccess) {
					alert("No tiene permiso de modificar registros.");
				} else {
					if (confirm("¿Está seguro de que desea actualizar los registros?")) {
						$(this).closest("form")[0].submit();
					} else {
						$('#InPerson').val("");
					}
				}
			}
		});

		if ($('#WorkingVehicle').val() === "False") {
			if ($('#FailureTypeId').val() === "1") {
				$('#WorkingVehicle').val("True");
				$('#FailureTypeId').val("1").prop("disabled", true);
			}
		} else {
			$('#FailureTypeId').val("1").prop("disabled", true);
		}

		$('#WorkingVehicle').change(function (event) {
			if ($(this).val() === "False") {
				$('#FailureTypeId').val("").prop("disabled", false);
			} else if ($(this).val() === "True") {
				$('#FailureTypeId').val("1").prop("disabled", true);
			}
		});

		$('#FailureTypeId').change(function (event) {
			if ($(this).val() === "1") {
				$('#WorkingVehicle').val("True");
			} else {
				$('#WorkingVehicle').val("False");
			}
		});

		$('#Year').change(function () {
			var yearId = $(this).val();
			$('#Make').empty().append('<option value="">Seleccione</option>');
			$('#VehicleDataId').empty().append('<option value="">Seleccione</option>');
			if (yearId) {
				$.getJSON(data.getMakesUrl, { yearId: yearId }, function (dataMakes) {
					$.each(dataMakes, function (index, makes) {
						$('#Make').append($('<option>', {
							value: makes.vehicleDataId,
							text: makes.make
						}));
					});
				});
			}
		});

		$('#Make').change(function () {
			var yearId = $('#Year').val();
			var make = $('#Make option:selected').text();
			$('#VehicleDataId').empty().append('<option value="">Seleccione</option>');
			if (yearId) {
				$.getJSON(data.getModelsUrl, { yearId: yearId, make: make }, function (dataModels) {
					$.each(dataModels, function (index, models) {
						$('#VehicleDataId').append($('<option>', {
							value: models.vehicleDataId,
							text: models.modelName
						}));
					});
				});
			}
		});
	});
})();